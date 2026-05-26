using Microsoft.AspNetCore.Mvc;
using System.Collections.Concurrent;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using TelegramQuizBot.Config;
using TelegramQuizBot.Data;
using TelegramQuizBot.Models;
using TelegramQuizBot.Models.Entities;
using TelegramQuizBot.Services;
using BotUser = Telegram.Bot.Types.User;           // Користувач з Telegram
using AppUser = TelegramQuizBot.Models.Entities.User;  // Ваш користувач з БД

namespace TelegramQuizBot.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BotController : ControllerBase
{
    private readonly ITelegramBotClient _botClient;
    private readonly ILogger<BotController> _logger;
    private readonly BotConfig _config;
    private readonly ITestLoader _testLoader;
    private readonly ApplicationDbContext _dbContext;

    // Зберігаємо сесії користувачів в пам'яті
    private static readonly ConcurrentDictionary<long, UserSession> _userSessions = new();

    public BotController(
        ITelegramBotClient botClient,
        ILogger<BotController> logger,
        BotConfig config,
        ITestLoader testLoader,
        ApplicationDbContext dbContext)
    {
        _botClient = botClient;
        _logger = logger;
        _config = config;
        _testLoader = testLoader;
        _dbContext = dbContext;
    }

    [HttpPost]
    public async Task<IActionResult> Post([FromBody] Update update)
    {
        try
        {
            if (update == null) return Ok();

            // Обробка повідомлень
            if (update.Message != null)
            {
                await HandleMessageAsync(update.Message);
            }
            // Обробка натискання кнопок
            else if (update.CallbackQuery != null)
            {
                await HandleCallbackQueryAsync(update.CallbackQuery);
            }

            return Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling update");
            return Ok();
        }
    }

    private async Task HandleMessageAsync(Message message)
    {
        var chatId = message.Chat.Id;
        var text = message.Text;

        // Зберігаємо користувача в БД
        await SaveUserIfNotExists(message.From);

        switch (text)
        {
            case "/start":
                await ShowMainMenu(chatId);
                break;

            case "/results":
                await ShowUserResults(chatId);
                break;

            default:
                await _botClient.SendMessage(
                    chatId: chatId,
                    text: "Використовуйте команди: /start - почати, /results - мої результати");
                break;
        }
    }

    private async Task ShowMainMenu(long chatId)
    {
        _logger.LogInformation($"Завантажую тести для користувача {chatId}");

        var tests = _testLoader.LoadAllTests();
        _logger.LogInformation($"Знайдено {tests.Count} тестів");

        if (tests.Count == 0)
        {
            _logger.LogWarning("Тести не знайдено!");
            await _botClient.SendMessage(
                chatId: chatId,
                text: "На жаль, тести не знайдено. Зверніться до адміністратора."
            );
            return;
        }

        var buttons = tests.Select(t =>
            InlineKeyboardButton.WithCallbackData(t.TestName, $"test_{t.TestName}")
        ).ToArray();

        var keyboard = new InlineKeyboardMarkup(buttons.Select(b => new[] { b }));

        await _botClient.SendMessage(
            chatId: chatId,
            text: "Оберіть тест:",
            replyMarkup: keyboard
        );
    }

    private async Task HandleCallbackQueryAsync(CallbackQuery callbackQuery)
    {
        var chatId = callbackQuery.Message!.Chat.Id;
        var data = callbackQuery.Data;

        if (data == null) return;

        if (data.StartsWith("test_"))
        {
            var testName = data[5..]; // Видаляємо "test_"
            await StartTest(chatId, testName);
        }
        else if (data.StartsWith("answer_"))
        {
            await ProcessAnswer(chatId, data);
        }
        else if (data == "next_question")
        {
            await SendNextQuestion(chatId);
        }

        await _botClient.AnswerCallbackQuery(callbackQuery.Id);
    }

    private async Task StartTest(long chatId, string testName)
    {
        var test = _testLoader.LoadTest(testName);
        if (test == null)
        {
            await _botClient.SendMessage(chatId, "Тест не знайдено");
            return;
        }

        var session = new UserSession
        {
            ChatId = chatId,
            CurrentTest = test,
            CurrentQuestionIndex = 0,
            UserAnswers = new List<string>(),
            TestStartTime = DateTime.Now,
            IsActive = true
        };

        _userSessions[chatId] = session;

        await SendQuestion(chatId, session);
    }

    private async Task SendQuestion(long chatId, UserSession session)
    {
        var question = session.CurrentTest!.Questions[session.CurrentQuestionIndex];

        var timeElapsed = DateTime.Now - session.TestStartTime;
        var timeLeft = session.CurrentTest.TimeLimit - (int)timeElapsed.TotalSeconds;

        string timeLeftText;
        if (timeLeft <= 0)
        {
            timeLeftText = "⏰ Час вичерпано!";
        }
        else
        {
            var minutes = timeLeft / 60;
            var seconds = timeLeft % 60;
            timeLeftText = minutes > 0
                ? $"⏱ Залишилось: {minutes} хв {seconds} сек"
                : $"⏱ Залишилось: {seconds} сек";
        }

        var buttons = question.Options.Select((opt, index) =>
            InlineKeyboardButton.WithCallbackData(opt, $"answer_{index}")
        ).ToArray();

        var keyboard = new InlineKeyboardMarkup(buttons.Select(b => new[] { b }));

        await _botClient.SendMessage(
            chatId: chatId,
            text: $"Питання {session.CurrentQuestionIndex + 1}/{session.CurrentTest.Questions.Count}\n{timeLeftText}\n\n{question.QuestionText}",
            replyMarkup: keyboard
        );
    }

    private async Task ProcessAnswer(long chatId, string data)
    {
        if (!_userSessions.TryGetValue(chatId, out var session) || !session.IsActive)
        {
            await _botClient.SendMessage(chatId, "Сесію не знайдено. Почніть тест заново /start");
            return;
        }

        var answerIndex = int.Parse(data[7..]); // Видаляємо "answer_"
        var currentQuestion = session.CurrentTest!.Questions[session.CurrentQuestionIndex];
        var selectedAnswer = currentQuestion.Options[answerIndex];

        session.UserAnswers.Add(selectedAnswer);

        // Перевіряємо час
        var timeElapsed = DateTime.Now - session.TestStartTime;
        if (timeElapsed.TotalSeconds > session.CurrentTest.TimeLimit)
        {
            await FinishTest(chatId, session, "Час вичерпано!");
            return;
        }

        // Наступне питання або фініш
        if (session.CurrentQuestionIndex + 1 >= session.CurrentTest.Questions.Count)
        {
            await FinishTest(chatId, session);
        }
        else
        {
            session.CurrentQuestionIndex++;
            await SendQuestion(chatId, session);
        }
    }

    private async Task SendNextQuestion(long chatId)
    {
        if (_userSessions.TryGetValue(chatId, out var session))
        {
            await SendQuestion(chatId, session);
        }
    }

    private async Task FinishTest(long chatId, UserSession session, string? message = null)
    {
        session.IsActive = false;

        // Підраховуємо результат
        int score = 0;
        for (int i = 0; i < session.CurrentTest!.Questions.Count; i++)
        {
            if (i < session.UserAnswers.Count &&
                session.UserAnswers[i] == session.CurrentTest.Questions[i].Answer)
            {
                score++;
            }
        }

        // Зберігаємо результат в БД
        var user = _dbContext.Users.FirstOrDefault(u => u.TelegramId == chatId);
        if (user != null)
        {
            _dbContext.TestResults.Add(new TestResult
            {
                UserId = user.Id,
                TestName = session.CurrentTest.TestName,
                Score = score,
                TotalQuestions = session.CurrentTest.Questions.Count,
                CompletedAt = DateTime.UtcNow
            });
            await _dbContext.SaveChangesAsync();
        }

        var resultText = message ?? "Тест завершено!";
        await _botClient.SendMessage(
            chatId: chatId,
            text: $"{resultText}\nВаш результат: {score}/{session.CurrentTest.Questions.Count}"
        );

        //await ShowMainMenu(chatId);
    }

    private async Task ShowUserResults(long chatId)
    {
        var user = _dbContext.Users.FirstOrDefault(u => u.TelegramId == chatId);
        if (user == null)
        {
            await _botClient.SendMessage(chatId, "У вас ще немає результатів");
            return;
        }

        var results = _dbContext.TestResults
            .Where(r => r.UserId == user.Id)
            .OrderByDescending(r => r.CompletedAt)
            .Take(10)
            .ToList();

        if (!results.Any())
        {
            await _botClient.SendMessage(chatId, "У вас ще немає результатів");
            return;
        }

        var resultText = "Ваші останні результати:\n\n";
        foreach (var r in results)
        {
            resultText += $"📊 {r.TestName}: {r.Score}/{r.TotalQuestions} ({r.CompletedAt:d})\n";
        }

        await _botClient.SendMessage(chatId, resultText);
    }

    private async Task SaveUserIfNotExists(BotUser? from)
    {
        if (from == null) return;

        var existingUser = _dbContext.Users.FirstOrDefault(u => u.TelegramId == from.Id);
        if (existingUser == null)
        {
            _dbContext.Users.Add(new AppUser
            {
                TelegramId = from.Id,
                FirstName = from.FirstName,
                Username = from.Username,
                RegisteredAt = DateTime.UtcNow
            });
            await _dbContext.SaveChangesAsync();
        }
    }

    [HttpGet("setwebhook")]
    public async Task<IActionResult> SetWebhook([FromQuery] string url)
    {
        try
        {
            await _botClient.SetWebhook(url);
            return Ok($"Webhook встановлено на {url}");
        }
        catch (Exception ex)
        {
            return BadRequest($"Помилка: {ex.Message}");
        }
    }
}