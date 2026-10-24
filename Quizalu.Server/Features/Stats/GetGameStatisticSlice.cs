using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Quizalu.Server.Features.Stats;

public static class GetGameStatisticSlice
{
    public static void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/games/{id}/statistic", async (string id) =>
        {
            return Results.Ok(new { GameId = id, Winner = "PlayerOne", Scores = new object[0] });
        });
    }
}
