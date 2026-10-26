using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Quizalu.Server.Features.Stats;

public static class GetStatsSlice
{
    //Global leaderboard in PG - caching in Redis by 10 min
    public static void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/stats", async () =>
        {
            return Results.Ok(new[] { new { Rank = 1, Name = "PlayerOne", WinRate = 0.95 } });
        });
    }
}
