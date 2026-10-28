public class User
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string AvatarUrl { get; private set; } = string.Empty;
    public string[]? Roles { get; set; } = new string[] { "player" };
    public User(Guid id, string name, string email, string passwordHash)
    {
        Id = id;
        Name = name;
        Email = email;
        PasswordHash = passwordHash;
    }
    public User(Guid id, string name, string email, string passwordHash, string avatarUrl, string[]? roles)
    {
        Id = id;
        Name = name;
        Email = email;
        PasswordHash = passwordHash;
        AvatarUrl = avatarUrl;
        Roles = roles ?? new string[] { "player" };
    }
}