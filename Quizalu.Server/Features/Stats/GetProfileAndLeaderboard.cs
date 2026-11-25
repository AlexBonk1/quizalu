using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Services;
using StackExchange.Redis;

namespace Quizalu.Server.Features.Stats;

public class GetProfileAndLeaderboard : IEndpoint
{
    public record LeaderboardRow
    {
        public long Rank { get; init; }
        public Guid UserId { get; init; }
        public string Username { get; init; } = string.Empty;
        public long TotalScore { get; init; }
        public long MatchesPlayed { get; init; }
    }

    public record MatchHistoryRow
    {
        public Guid MatchId { get; init; }
        public DateTime PlayedAt { get; init; }
        public int Score { get; init; }
        public int Rank { get; init; }
        public int PlayersCount { get; init; }
    }

    public record UserProfileResponse
    {
        public Guid UserId { get; init; }
        public string Username { get; init; } = string.Empty;
        public string? Email { get; init; }
        public long TotalScore { get; init; }
        public long MatchesPlayed { get; init; }
        public long GlobalRank { get; init; }
        public List<MatchHistoryRow> RecentMatches { get; init; } = new();
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/leaderboard", async (IConnectionMultiplexer redis, IDbConnectionService db) =>
        {
            await MatchStatsSyncService.SyncAllActiveGamesAsync(redis, db);

            using var conn = await db.CreateConnectionAsync();
            const string sql = @"
                SELECT
                    RANK() OVER (ORDER BY COALESCE(SUM(mr.score), 0) DESC, COUNT(mr.match_id) DESC) AS Rank,
                    u.id AS UserId,
                    u.username AS Username,
                    COALESCE(SUM(mr.score), 0) AS TotalScore,
                    COUNT(mr.match_id) AS MatchesPlayed
                FROM users u
                LEFT JOIN match_results mr ON mr.user_id = u.id
                GROUP BY u.id, u.username
                ORDER BY TotalScore DESC, MatchesPlayed DESC, u.username ASC
                LIMIT 50";
            var rows = (await conn.QueryAsync<LeaderboardRow>(sql)).ToList();
            return Results.Ok(rows);
        })
        .AllowAnonymous()
        .WithTags("Stats");

        app.MapGet("/api/users/me/profile", async (ClaimsPrincipal user, IConnectionMultiplexer redis, IDbConnectionService db) =>
        {
            await MatchStatsSyncService.SyncAllActiveGamesAsync(redis, db);

            var userIdStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value;
            if (!Guid.TryParse(userIdStr, out var userId))
                return Results.Unauthorized();

            using var conn = await db.CreateConnectionAsync();
            const string rankSql = @"
                WITH ranked AS (
                    SELECT
                        RANK() OVER (ORDER BY COALESCE(SUM(mr.score), 0) DESC, COUNT(mr.match_id) DESC) AS Rank,
                        u.id AS UserId,
                        u.username AS Username,
                        u.email AS Email,
                        COALESCE(SUM(mr.score), 0) AS TotalScore,
                        COUNT(mr.match_id) AS MatchesPlayed
                    FROM users u
                    LEFT JOIN match_results mr ON mr.user_id = u.id
                    GROUP BY u.id, u.username, u.email
                )
                SELECT UserId, Username, Email, TotalScore, MatchesPlayed, Rank AS GlobalRank
                FROM ranked
                WHERE UserId = @UserId";

            var profile = await conn.QueryFirstOrDefaultAsync<UserProfileResponse>(rankSql, new { UserId = userId });
            if (profile == null)
                return Results.NotFound();

            const string historySql = @"
                SELECT
                    mr.match_id AS MatchId,
                    m.played_at AS PlayedAt,
                    mr.score AS Score,
                    mr.rank AS Rank,
                    m.players_count AS PlayersCount
                FROM match_results mr
                JOIN matches m ON m.id = mr.match_id
                WHERE mr.user_id = @UserId
                ORDER BY m.played_at DESC
                LIMIT 15";
            var history = (await conn.QueryAsync<MatchHistoryRow>(historySql, new { UserId = userId })).ToList();

            return Results.Ok(profile with { RecentMatches = history });
        })
        .RequireAuthorization()
        .WithTags("Stats");
    }
}
