using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions.Repositories;

namespace Quizalu.Server.Features.Games;

public static class GetGamesSlice
{
    public record Request(int Page = 1, int PageSize = 10, string? Filter = null);

    public static void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/games", async (int page, int pageSize, string? filter) =>
        {
            return Results.Ok(new[] { new { Id = Guid.NewGuid(), Title = "Room 1" } });
        });
    }
}
