namespace TelegramQuizBot.Models.Entities;

public class User
{
    public int Id { get; set; }
    public long TelegramId { get; set; }
    public string? FirstName { get; set; }
    public string? Username { get; set; }
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;
}