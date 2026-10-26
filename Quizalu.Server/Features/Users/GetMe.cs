using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Features.Users;

//me in pg
public class GetMe : IEndpoint
{
    public record Response(Guid Id, string Name, decimal Balance, string AvatarUrl);

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/users/me", async () =>
        {
            return Results.Ok(new Response(Guid.NewGuid(), "PlayerOne", 100, "avatar.png"));
        });
    }
}
