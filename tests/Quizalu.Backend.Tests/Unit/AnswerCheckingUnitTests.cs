using Quizalu.Server.Domain.Services;
using Quizalu.Server.Services;

namespace Quizalu.Backend.Tests.Unit;

public class AnswerCheckingUnitTests
{
    private readonly AnswerNormalizerService _normalizer = new();
    private readonly AnswerCheckerService _checker = new();

    [Theory]
    [InlineData("Ёлка!", "елк")]
    [InlineData("  Пётр   Первый  ", "петр 1")]
    [InlineData("третий", "3")]
    [InlineData("второй", "2")]
    [InlineData("   ", "")]
    public void Normalize_AppliesLowercaseYoReplacementStemmingAndNumbers(string input, string expected)
    {
        // Arrange & Act
        var actual = _normalizer.Normalize(input);

        // Assert
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("Москва", "москва", true)]
    [InlineData("Ёлка", "елка", true)]
    [InlineData("Красная площадь!", "красной площади", true)]
    [InlineData("космонавт", "касмонавт", true)]
    [InlineData("программирование", "праграмирование", true)]
    [InlineData("кот", "кит", false)]
    [InlineData("Москва", "Париж", false)]
    [InlineData("Москва", "", false)]
    [InlineData("", "Москва", false)]
    [InlineData("   ", "   ", false)]
    public void CheckAnswer_HandlesExactStemmedFuzzyAndInvalidInputs(string correct, string userAnswer, bool expected)
    {
        // Arrange & Act
        var actual = _checker.CheckAnswer(correct, userAnswer, _normalizer);

        // Assert
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void BuildDeterministicHint_IsDeterministicAndRevealsMoreLettersPerStage(int stage)
    {
        // Arrange
        var gameId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var questionId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        const string answer = "Антарктида, юг!";

        // Act
        var first = GameHintBackgroundService.BuildDeterministicHint(gameId, questionId, answer, stage);
        var second = GameHintBackgroundService.BuildDeterministicHint(gameId, questionId, answer, stage);

        // Assert
        Assert.Equal(first, second);
        Assert.Equal(answer.Length, first.Length);
        Assert.Contains(",", first);
        Assert.Contains("!", first);
        if (stage == 1)
        {
            Assert.Equal("__________, __!", first);
        }
        else
        {
            Assert.Contains("_", first);
            Assert.NotEqual("__________, __!", first);
        }
    }

    [Fact]
    public void BuildDeterministicHint_EmptyAnswer_ReturnsEmptyString()
    {
        // Arrange & Act
        var result = GameHintBackgroundService.BuildDeterministicHint(Guid.NewGuid(), Guid.NewGuid(), "", 2);

        // Assert
        Assert.Equal(string.Empty, result);
    }
}
