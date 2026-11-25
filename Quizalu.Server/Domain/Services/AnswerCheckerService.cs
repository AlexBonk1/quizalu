namespace Quizalu.Server.Domain.Services;

public interface IAnswerCheckerService
{
    bool CheckAnswer(string correctAnswer, string userAnswer, IAnswerNormalizerService normalizer);
}

public class AnswerCheckerService : IAnswerCheckerService
{
    public bool CheckAnswer(string correctAnswer, string userAnswer, IAnswerNormalizerService normalizer)
    {
        if (string.IsNullOrWhiteSpace(correctAnswer) || string.IsNullOrWhiteSpace(userAnswer))
            return false;

        // 1. Direct normalized comparison without double-stemming
        string cleanCorrect = CleanRaw(correctAnswer);
        string cleanUser = CleanRaw(userAnswer);
        if (cleanUser == cleanCorrect)
            return true;

        // 2. Stemmed comparison (both normalized exactly once)
        string normCorrect = normalizer.Normalize(correctAnswer);
        string normUser = normalizer.Normalize(userAnswer);
        if (normUser == normCorrect)
            return true;

        // 3. Fuzzy Levenshtein tolerance for longer answers (typos protection)
        int maxDist = GetThreshold(Math.Min(normCorrect.Length, cleanCorrect.Length));
        if (maxDist > 0)
        {
            if (CalculateLevenshteinDistance(normUser, normCorrect) <= maxDist)
                return true;
            if (CalculateLevenshteinDistance(cleanUser, cleanCorrect) <= maxDist)
                return true;
        }

        return false;
    }

    private static string CleanRaw(string s)
    {
        var lower = s.ToLowerInvariant().Replace('ё', 'е').Trim();
        var chars = lower.Select(c => char.IsPunctuation(c) ? ' ' : c).ToArray();
        return string.Join(" ", new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static int CalculateLevenshteinDistance(string a, string b)
    {
        int n = a.Length;
        int m = b.Length;
        if (n == 0) return m;
        if (m == 0) return n;

        var prev = new int[m + 1];
        var curr = new int[m + 1];
        for (int j = 0; j <= m; j++) prev[j] = j;

        for (int i = 1; i <= n; i++)
        {
            curr[0] = i;
            for (int j = 1; j <= m; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                curr[j] = Math.Min(
                    Math.Min(curr[j - 1] + 1, prev[j] + 1),
                    prev[j - 1] + cost);
            }
            (prev, curr) = (curr, prev);
        }

        return prev[m];
    }

    private static int GetThreshold(int length)
    {
        if (length < 5) return 0;
        if (length < 10) return 1;
        return 2;
    }
}
