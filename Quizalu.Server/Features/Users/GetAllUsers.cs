using Dapper;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Features.Users;

public class GetAllUsers : IEndpoint
{
    public record UserItemDto
    {
        public Guid Id { get; init; }
        public string Username { get; init; } = string.Empty;
        public string? Email { get; init; }
        public string[] Roles { get; init; } = ["player"];
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/users", async (IDbConnectionService db, CancellationToken ct) =>
        {
            using var conn = await db.CreateConnectionAsync();
            const string sql = @"SELECT id AS Id, username AS Username, email AS Email, COALESCE(roles, ARRAY['player']) AS Roles FROM users ORDER BY username";
            var users = (await conn.QueryAsync<UserItemDto>(sql)).ToList();
            return Results.Ok(users);
        })
        .RequireAuthorization(policy => policy.RequireRole("admin"))
        .WithTags("Users");
    }
}
