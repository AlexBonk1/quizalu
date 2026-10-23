
namespace Quizalu.Server.Domain;


public class Question
{
    public Guid Id { get; private set; } 
    public string Text { get; private set; }
    public int Cost { get; private set; } = 5;
    public string Answer { get; private set; }
    public string NormalizedAnswer { get; private set; }
    public Question(Guid id, string text, string correctAnswer, string? normalizedAnswer =null)
    {
        Id = id;
        Text = text;
        Answer = correctAnswer;
        if (normalizedAnswer == null)
        {
            NormalizedAnswer = correctAnswer;
        }
        else
        {
            NormalizedAnswer = normalizedAnswer;
        }
    }
}