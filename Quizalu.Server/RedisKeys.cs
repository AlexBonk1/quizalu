public static class RedisKeys
{
    public static string Prefix => "quizalu";
    public static string Lobbies => $"{Prefix}:lobbies:active";
    public static string LobbySettings(Guid gameId) => $"{Prefix}:game:{gameId}:info";
    public static string Scores(Guid gameId) => $"{Prefix}:game:{gameId}:scores";
    public static string Answers(Guid gameId) => $"{Prefix}:game:{gameId}:stats";

    public static string Questions(Guid gameId) => $"{Prefix}:game:{gameId}:questions";
    public static string CachePrefix => $"{Prefix}:cache";
}