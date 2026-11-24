using Dapper;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Features.Users;

public class SetUserRole : IEndpoint
{
    public record Request(bool IsAdmin);

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/users/{id:guid}/role", async (Guid id, Request req, IDbConnectionService db, CancellationToken ct) =>
        {
            using var conn = await db.CreateConnectionAsync();
            var newRoles = req.IsAdmin ? new[] { "admin", "player" } : new[] { "player" };
            var affected = await conn.ExecuteAsync(
                "UPDATE users SET roles = @Roles WHERE id = @Id",
                new { Id = id, Roles = newRoles });

            if (affected == 0)
                return Results.NotFound(new { message = "User not found." });

            return Results.Ok(new { id, roles = newRoles });
        })
        .RequireAuthorization(policy => policy.RequireRole("admin"))
        .WithTags("Users");
    }
}
