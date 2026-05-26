using TelegramQuizBot.Models;

namespace TelegramQuizBot.Services;

public interface ITestLoader
{
    List<Test> LoadAllTests();
    Test? LoadTest(string testName);
}