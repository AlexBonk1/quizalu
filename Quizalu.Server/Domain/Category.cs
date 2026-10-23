namespace Quizalu.Server.Domain;

public class Category
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Name { get; private set; } = string.Empty;

    public Category(string name)
    {
        Name = name;
    }
    public void UpdateName(string newName)
    {
        Name = newName;
    }

}