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

public class GetUserStatisticSlice : IEndpoint
{
    public record Request(Guid UserId);

    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.UserId).NotEmpty().WithMessage("User ID cannot be empty.");
        }
    }

    public record UserStatisticDto(
        long TotalScore,
        long MatchesPlayed,
        long GlobalRank
    );

    private const string SqlQuery = @"
        SELECT 
            total_score AS TotalScore, 
            matches_played AS MatchesPlayed, 
            global_rank AS GlobalRank 
        FROM user_global_ranks 
        WHERE user_id = @UserId;
    ";

    public async Task<ErrorOr<UserStatisticDto>> Handle(
        Request request,
        IDbConnectionService connectionService,
        HybridCache cache,
        CancellationToken cancellationToken)
    {
        string cacheKey = $"user:{request.UserId}:statistic";

        // Кэшируем статистику пользователя с помощью HybridCache
        var stat = await cache.GetOrCreateAsync(
            cacheKey,
            async token =>
            {
                using var connection = await connectionService.CreateConnectionAsync();
                return await connection.QuerySingleOrDefaultAsync<UserStatisticDto>(SqlQuery, new { UserId = request.UserId });
            },
            cancellationToken: cancellationToken
        );

        if (stat == null)
        {
            return Error.NotFound("UserStatistic.NotFound", $"Statistics for user '{request.UserId}' were not found.");
        }

        return stat;
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/users/{id:guid}/statistic", async (
            Guid id,
            IDbConnectionService connectionService,
            HybridCache cache,
            CancellationToken cancellationToken) =>
        {
            var request = new Request(id);
            var slice = new GetUserStatisticSlice();
            var result = await slice.Handle(request, connectionService, cache, cancellationToken);

            return result.ToResult(data => Results.Ok(data));
        })
        .WithTags("Stats")
        .RequireAuthorization()
        .AddEndpointFilter<ValidationFilter<Request>>();
    }
}
