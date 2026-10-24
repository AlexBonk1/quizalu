using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Quizalu.Server.Features.Games;

public static class GetGameByIdSlice
{
    public static void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/games/{id}", async (string id) =>
        {
            return Results.Ok(new { Id = id, Title = "Room Preview", Players = new string[0] });
        });
    }
}
