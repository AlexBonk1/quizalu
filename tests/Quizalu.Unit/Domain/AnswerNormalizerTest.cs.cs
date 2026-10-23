using Xunit;
using Quizalu.Server.Domain;
using Quizalu.Server.Domain.Services;
using ErrorOr;

namespace Quizalu.Unit.Domain;

public class AnswerNormalizerTests
{
    private readonly AnswerNormalizerService _normalizer = new();

    public static IEnumerable<object[]> GetTestDataFromCsv()
    {
        var lines = File.ReadAllLines("TestData/normalize_cases.csv");
        
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("//")) 
                continue;

            var parts = line.Split(',');
            if (parts.Length >= 2)
            {
                yield return new object[] { parts[0].Trim(), parts[1].Trim() };
            }
        }
    }

    [Theory]
    [MemberData(nameof(GetTestDataFromCsv))]
    public void Normalize_WithCsvData_ReturnsExpectedResult(string input, string expected)
    {
        var result = _normalizer.Normalize(input);
        Assert.Equal(expected, result);
    }
}