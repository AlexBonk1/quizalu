namespace Quizalu.Server.Domain;

public class Player
{
    public Guid Id { get; private set; } 
    public string Name { get; private set; } = string.Empty;
    public string AvatarUrl { get; private set; } = string.Empty;
    public int Score { get; set; } = 0;

    public Player(Guid id, string name, string avatarUrl)
    {
        Id = id;
        Name = name;
        AvatarUrl = avatarUrl;
    }

    public void AddPoints(int score)
    {
        Score += score;
    }
}