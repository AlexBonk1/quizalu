namespace Quizalu.Server.Domain.Services;

public interface IAnswerCheckerService
{
    bool CheckAnswer(ActiveQuestionState questionState, string answer);
}

public class AnswerCheckerService : IAnswerCheckerService
{
    public bool CheckAnswer(ActiveQuestionState questionState, string answer)
    {
        return true;
    }
}