using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Quizalu.Server.Features.Stats;

public static class GetUserStatisticSlice
{
    public static void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/users/{id}/statistic", async (Guid id) =>
        {
            return Results.Ok(new { UserId = id, GamesPlayed = 10, Wins = 8 });
        });
    }
}
