using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Quizalu.Server.Features.Games;

public static class CreateGameSlice
{
    public record Request(string Title);
    public record Response(string GameId);

    public class Validator
    {
        public static ErrorOr<Request> Validate(Request request)
        {
            if (string.IsNullOrWhiteSpace(request.Title))
                return Error.Validation("Title.Empty", "Game title cannot be empty.");
            return request;
        }
    }

    public static void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/games", async (Request req) =>
        {
            var val = Validator.Validate(req);
            if (val.IsError) return Results.BadRequest(val.Errors);

            return Results.Ok(new Response(Guid.NewGuid().ToString()));
        });
    }
}
