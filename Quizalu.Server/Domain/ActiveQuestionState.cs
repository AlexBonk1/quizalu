using System.Text;
namespace Quizalu.Server.Domain;
public class ActiveQuestionState
{
    public int BasePoints { get; private set; } = 1;
    public int HintPenalty { get; private set; } = 1;
    public string CorrectAnswer { get; private set; }
    public string NormalizedAnswer { get; private set; }
    private int _hintCount = 0;
    private int RawWordLenght => CorrectAnswer
    .Where(c => !char.IsWhiteSpace(c) && !char.IsPunctuation(c)).Count(); 
    public int MaxHints = 4;
    private List<int> revealedLetterIndices = new List<int>();
    private HashSet<int> openedLetters = new HashSet<int>();
    public ActiveQuestionState(string correctAnswer, string normalizedAnswer, int basePoints = 1, int hintPenalty = 1, int maxHints = 4)
    {
        this.CorrectAnswer = correctAnswer;
        this.NormalizedAnswer = normalizedAnswer;
        BasePoints = basePoints;
        HintPenalty = hintPenalty;
        MaxHints = maxHints;
        FillIndices();
    }
    private void FillIndices()
    {
        for (int i = 0; i < CorrectAnswer.Length; i++)
        {
            if (!char.IsWhiteSpace(CorrectAnswer[i]) && !char.IsPunctuation(CorrectAnswer[i]))
            {
                revealedLetterIndices.Add(i);
            }
        }
        revealedLetterIndices = revealedLetterIndices.OrderBy(x => Random.Shared.Next()).ToList();           
    }

    public int CalculateCurrentReward()
    {
        int currentScore = BasePoints - HintPenalty * _hintCount;
        return Math.Max(1, currentScore); 
    }

/// <summary>
/// Домен глупый и будет сравнивать чисто по строкам, без всяких нормализаций и т.д.
/// Нормализуем с помощью сервиса, который будет вызываться в Application слое
/// </summary>
    public bool IsCorrectAnswer(string answer)
    {
        return NormalizedAnswer == answer;
    }
    public string GetHint()
    {
        StringBuilder hintBuilder = new StringBuilder();
        if(_hintCount >= MaxHints)
        {
            return CorrectAnswer;
        }
        for(int i =0; i< _hintCount*RawWordLenght/MaxHints; i++)
        {
            if (i < revealedLetterIndices.Count)
            {
                openedLetters.Add(revealedLetterIndices[i]);
            }
        }
        for(int i = 0; i < CorrectAnswer.Length; i++)
        {
            if (openedLetters.Contains(i))
            {
                hintBuilder.Append(CorrectAnswer[i]);
            }
            else if (!char.IsWhiteSpace(CorrectAnswer[i]) && !char.IsPunctuation(CorrectAnswer[i]))
            {
                hintBuilder.Append('_');
            }
            else
            {
                hintBuilder.Append(CorrectAnswer[i]);
            }
        }

        _hintCount++;
        return hintBuilder.ToString();
    }
}