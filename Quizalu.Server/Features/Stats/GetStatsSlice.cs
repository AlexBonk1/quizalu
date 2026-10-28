using Dapper;
using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Extensions;

namespace Quizalu.Server.Features.Stats;

public class GetStatsSlice : IEndpoint
{
    public record LeaderboardEntryResponse(int Rank, string Name, double WinRate);

    const string sql = @"
        SELECT 
            ROW_NUMBER() OVER (ORDER BY wins DESC) AS Rank, 
            username AS Name, 
            CAST(wins AS FLOAT) / NULLIF(total_games, 0) AS WinRate 
        FROM users 
        ORDER BY wins DESC 
        LIMIT 100";

    public static async Task<ErrorOr<IEnumerable<LeaderboardEntryResponse>>> HandleAsync(
        IDbConnectionService dbConnectionService,
        HybridCache hybridCache,
        ILogger<GetStatsSlice> logger,
        CancellationToken cancellationToken)
    {
        try
        {
            var leaderboard = await hybridCache.GetOrCreateAsync(
                "global-leaderboard",
                async cancel =>
                {
                    using var connection = await dbConnectionService.CreateConnectionAsync();
                    var result = await connection.QueryAsync<LeaderboardEntryResponse>(sql);
                    return result.ToList();
                },
                options: new HybridCacheEntryOptions
                {
                    Expiration = TimeSpan.FromMinutes(10),
                    LocalCacheExpiration = TimeSpan.FromMinutes(2)
                },
                cancellationToken: cancellationToken
            );

            return leaderboard;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred while fetching global stats/leaderboard.");
            return Error.Failure("Stats.FetchError", "An error occurred while retrieving statistics.");
        }
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/stats", async (
            IDbConnectionService dbConnectionService,
            HybridCache hybridCache,
            ILogger<GetStatsSlice> logger,
            CancellationToken cancellationToken) =>
        {
            var result = await HandleAsync(dbConnectionService, hybridCache, logger, cancellationToken);
            
            return result.ToResult(data => Results.Ok(data));
        })
        .WithName("GetGlobalStats")
        .WithTags("Stats")
        .AllowAnonymous();
    }
}
