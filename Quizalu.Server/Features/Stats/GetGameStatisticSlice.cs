using Dapper;
using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Hybrid;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Extensions;

namespace Quizalu.Server.Features.Stats;

public class GetGameStatisticSlice : IEndpoint
{
    public record Request(Guid GameId);

    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.GameId).NotEmpty().WithMessage("Game ID cannot be empty.");
        }
    }

    public record GameStatisticDto{
        public Guid UserId;
        public DateTime PlayedAt;
        public int PlayersCount;
        public int Score;
        public long Rank;
    }

    private const string SqlQuery = @"
        SELECT 
            mr.user_id AS UserId,
            m.played_at AS PlayedAt,
            m.players_count AS PlayersCount,
            mr.score AS Score,
            RANK() OVER (PARTITION BY m.id ORDER BY mr.score DESC) AS Rank
        FROM matches m
        LEFT JOIN match_results mr ON mr.match_id = m.id
        WHERE m.id = @GameId;
    ";

    public async Task<ErrorOr<IEnumerable<GameStatisticDto>>> Handle(
        Request request,
        IDbConnectionService connectionService,
        HybridCache cache,
        CancellationToken cancellationToken)
    {
        string cacheKey = $"game:{request.GameId}:statistic";

        var stats = await cache.GetOrCreateAsync(
            cacheKey,
            async token =>
            {
                using var connection = await connectionService.CreateConnectionAsync();
                var result = await connection.QueryAsync<GameStatisticDto>(SqlQuery, new { GameId = request.GameId });
                return result.ToList();
            },
            cancellationToken: cancellationToken
        );

        if (stats == null || !stats.Any())
        {
            return Error.NotFound("GameStatistic.NotFound", $"Statistics for game '{request.GameId}' were not found.");
        }

        return stats;
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/games/{id:guid}/statistic", async (
            Guid id,
            IDbConnectionService connectionService,
            HybridCache cache,
            CancellationToken cancellationToken) =>
        {
            var request = new Request(id);
            var result = await Handle(request, connectionService, cache, cancellationToken);

            return result.ToResult(data => Results.Ok(data));
        })
        .WithTags("Stats")
        .AddEndpointFilter<ValidationFilter<Request>>();
    }
}
