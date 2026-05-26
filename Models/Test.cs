using YamlDotNet.Serialization;

namespace TelegramQuizBot.Models;

public class Test
{
    public string TestName { get; set; } = string.Empty;
    public int TimeLimit { get; set; }
    public List<Question> Questions { get; set; } = new();
}

public class Question
{
    public int Id { get; set; }

    [YamlMember(Alias = "question")]
    public string QuestionText { get; set; } = string.Empty;
    public List<string> Options { get; set; } = new();
    public string Answer { get; set; } = string.Empty;
    public string? Image { get; set; }
    public string? Audio { get; set; }
    public string? Video { get; set; }
}