namespace Quizalu.Server.Domain.Services;

public interface IAnswerCheckerService
{
    bool CheckAnswer(string correctAnswer, string userAnswer, IAnswerNormalizerService normalizer);
}

public class AnswerCheckerService : IAnswerCheckerService
{
    /// <summary>
    /// Check answer pipeline:
    /// 1. Normalize answer (remove punctuation, lowercase, etc.) 
    /// 2. Check levanstein distance (or other metric) between normalized answer and correct answer
    /// levanstain distance scales with the length of the correct answer, so we can use a threshold based on the length of the correct answer.
    /// Ex.: lev. distance threshold = max(1, length(correct answer) / 5)
    /// </summary>
    /// <param name="correctAnswer"></param>
    /// <param name="userAnswer"></param>
    /// <returns></returns>
    public bool CheckAnswer(string correctAnswer, string userAnswer, IAnswerNormalizerService _normalizer)
    {
        string normalizedUser = _normalizer.Normalize(userAnswer);
        
        // int distance = CalculateLevenshteinDistance(normalizedUser, correctAnswer);
        // return distance <= GetThreshold(correctAnswer.Length);
        return normalizedUser == correctAnswer;
    }

    private int CalculateLevenshteinDistance(string a, string b)
    {
        // Implement Levenshtein distance calculation here
        return 0;
    }
    private int GetThreshold(int length)
    {
        return Math.Max(1, length / 5);
    }
}