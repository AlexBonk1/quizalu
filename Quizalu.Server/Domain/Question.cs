
namespace Quizalu.Server.Domain;


public class Question
{
    public Guid Id { get; private set; } 
    public string Text { get; private set; }
    public int Cost { get; private set; } = 5;
    public string CorrectAnswer { get; private set; }
    public Question(Guid id, string text, string correctAnswer)
    {
        Id = id;
        Text = text;
        CorrectAnswer = correctAnswer;
    }
}