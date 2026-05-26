namespace TelegramQuizBot.Models.Entities;

public class TestResult
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string TestName { get; set; } = string.Empty;
    public int Score { get; set; }
    public int TotalQuestions { get; set; }
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
}