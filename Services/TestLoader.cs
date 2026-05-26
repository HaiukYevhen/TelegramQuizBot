using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
using TelegramQuizBot.Models;

namespace TelegramQuizBot.Services;

public class TestLoader : ITestLoader
{
    private readonly string _testsDirectory;
    private readonly IDeserializer _deserializer;
    private Dictionary<string, Test>? _testsCache;

    public TestLoader()
    {
        _testsDirectory = Path.Combine(Directory.GetCurrentDirectory(), "Tests");

        _deserializer = new DeserializerBuilder()
            .WithNamingConvention(UnderscoredNamingConvention.Instance)
            .IgnoreUnmatchedProperties()
            .Build();

        if (!Directory.Exists(_testsDirectory))
        {
            Directory.CreateDirectory(_testsDirectory);
        }
    }

    public List<Test> LoadAllTests()
    {
        LoadTestsToCache();
        return _testsCache?.Values.ToList() ?? new();
    }

    public Test? LoadTest(string testName)
    {
        LoadTestsToCache();
        return _testsCache?.GetValueOrDefault(testName);
    }

    private void LoadTestsToCache()
    {
        if (_testsCache != null) return;

        _testsCache = new Dictionary<string, Test>();

        var yamlFiles = Directory.GetFiles(_testsDirectory, "*.yml")
                         .Concat(Directory.GetFiles(_testsDirectory, "*.yaml"))
                         .ToArray();

        foreach (var file in yamlFiles)
        {
            try
            {
                var yamlContent = File.ReadAllText(file);
                var test = _deserializer.Deserialize<Test>(yamlContent);
                if (test != null && !string.IsNullOrEmpty(test.TestName))
                {
                    _testsCache[test.TestName] = test;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading test from {file}: {ex.Message}");
            }
        }
    }
}