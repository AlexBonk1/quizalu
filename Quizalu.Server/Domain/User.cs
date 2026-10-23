public class User
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string AvatarUrl { get; private set; } = string.Empty;
    public User(string name, string email, string passwordHash, string avatarUrl)
    {
        Id = Guid.NewGuid();
        Name = name;
        Email = email;
        PasswordHash = passwordHash;
        AvatarUrl = avatarUrl;
    }
}