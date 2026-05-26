namespace TelegramQuizBot.Models;

public class UserSession
{
    public long ChatId { get; set; }
    public Test? CurrentTest { get; set; }
    public int CurrentQuestionIndex { get; set; }
    public List<string> UserAnswers { get; set; } = new();
    public DateTime TestStartTime { get; set; }
    public bool IsActive { get; set; }
}
