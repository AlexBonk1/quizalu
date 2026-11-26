namespace Quizalu.Frontend.Models;

public class UserLoginDto
{
    public string Provider { get; set; } = "password";
    public string? Email { get; set; }
    public string? Username { get; set; }
    public string Password { get; set; } = string.Empty;
}

public class UserRegisterDto
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string AvatarUrl { get; set; } = "default";
}

public class AuthTokenResponse
{
    public string Token { get; set; } = string.Empty;
}

public class AuthResult
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
}

public class UserSession
{
    public Guid UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = new();
    public bool IsGuest { get; set; }
    public bool IsAuthenticated => UserId != Guid.Empty || !string.IsNullOrWhiteSpace(Username);
    public bool IsAdmin => Roles.Any(r => r.Equals("admin", StringComparison.OrdinalIgnoreCase));
}

public class CategoryDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class RoomOptionsDto
{
    public bool FiniteQuestions { get; set; } = true;
    public int MaxPlayers { get; set; } = 8;
    public int QuestionTimeLimit { get; set; } = 45;
    public int QuestionChunkSize { get; set; } = 10;
    public Guid? CategoryId { get; set; }
    public int Difficulty { get; set; } = 0; // 0 = Любая, 1 = Лёгкая, 2 = Средняя, 3 = Сложная
}

public class CreateGameRequest
{
    public string Title { get; set; } = string.Empty;
    public RoomOptionsDto Options { get; set; } = new();
}

public class GameCreatedResponse
{
    public Guid GameId { get; set; }
}

public class GameSummaryDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public int MaxPlayers { get; set; }
    public int CurrentPlayers { get; set; }
    public string Status { get; set; } = "Lobby";
    public Guid OwnerId { get; set; }
}

public class PlayerScoreDto
{
    public string UserId { get; set; } = string.Empty;
    public double Score { get; set; }
    public string Username { get; set; } = string.Empty;
}

public class GameDetailsDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public int MaxPlayers { get; set; }
    public int CurrentPlayers { get; set; }
    public string Status { get; set; } = "Lobby";
    public Guid OwnerId { get; set; }
    public List<PlayerScoreDto> Scores { get; set; } = new();
}

public class PrivateRoomMeta
{
    public Guid GameId { get; set; }
    public string Code { get; set; } = string.Empty;
    public int RoundTimeSeconds { get; set; } = 45;
    public int TotalRounds { get; set; } = 10;
}

public class QuestionDto
{
    public Guid? Id { get; set; }
    public Guid? QuestionId { get; set; }
    public int QuestionNumber { get; set; }
    public string Text { get; set; } = string.Empty;
    public string? Answer { get; set; }
    public int TotalQuestions { get; set; } = 10;
    public long? StartedAtUnixMs { get; set; }
    public int TimeLimitSeconds { get; set; } = 45;
    public string? CurrentHint { get; set; }
    public Guid? ResolvedId => QuestionId ?? Id;
}

public class RoundEndedEventDto
{
    public string CorrectAnswer { get; set; } = string.Empty;
    public Guid? WinnerUserId { get; set; }
    public int PointsAwarded { get; set; }
    public bool TimedOut { get; set; }
}

public class HintEventDto
{
    public int HintNumber { get; set; }
    public string HintText { get; set; } = string.Empty;
}

public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public class AdminQuestionItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
    public int Difficulty { get; set; } = 3;
    public string Status { get; set; } = "approved";
    public int Rating { get; set; }
    public bool IsEditing { get; set; }
    public bool IsNew { get; set; }
}

public class LeaderboardEntryDto
{
    public long Rank { get; set; }
    public Guid UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public long TotalScore { get; set; }
    public long MatchesPlayed { get; set; }
}

public class MatchHistoryItemDto
{
    public Guid MatchId { get; set; }
    public DateTime PlayedAt { get; set; }
    public int Score { get; set; }
    public int Rank { get; set; }
    public int PlayersCount { get; set; }
}

public class UserProfileDto
{
    public Guid UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? Email { get; set; }
    public long TotalScore { get; set; }
    public long MatchesPlayed { get; set; }
    public long GlobalRank { get; set; }
    public List<MatchHistoryItemDto> RecentMatches { get; set; } = new();
}

public class SaveQuestionRequest
{
    public Guid CategoryId { get; set; }
    public string Text { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
    public int Difficulty { get; set; } = 3;
}

public class AdminUserItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = new();
    public bool IsAdmin => Roles.Any(r => r.Equals("admin", StringComparison.OrdinalIgnoreCase));
    public string RoleDisplay => IsAdmin ? "admin" : "player";
    public bool IsBanned { get; set; }
    public string? BanReason { get; set; }
}
