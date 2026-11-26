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

    public record PagedUsersResponse(List<UserItemDto> Items, int TotalCount, int Page, int PageSize);

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/users", async (string? search, int? page, int? pageSize, IDbConnectionService db, CancellationToken ct) =>
        {
            int currentPage = Math.Max(1, page ?? 1);
            int currentSize = Math.Clamp(pageSize ?? 25, 1, 200);
            int offset = (currentPage - 1) * currentSize;

            using var conn = await db.CreateConnectionAsync();
            var whereSql = " WHERE 1=1";
            var param = new DynamicParameters();

            if (!string.IsNullOrWhiteSpace(search))
            {
                whereSql += " AND (username ILIKE @Search OR COALESCE(email, '') ILIKE @Search)";
                param.Add("Search", $"%{search.Trim()}%");
            }

            var totalCount = await conn.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM users{whereSql}", param);

            param.Add("Limit", currentSize);
            param.Add("Offset", offset);

            var dataSql = $@"
                SELECT id AS Id, username AS Username, email AS Email, COALESCE(roles, ARRAY['player']) AS Roles
                FROM users
                {whereSql}
                ORDER BY username
                LIMIT @Limit OFFSET @Offset";
            var users = (await conn.QueryAsync<UserItemDto>(dataSql, param)).ToList();

            return Results.Ok(new PagedUsersResponse(users, totalCount, currentPage, currentSize));
        })
        .RequireAuthorization(policy => policy.RequireRole("admin"))
        .WithTags("Users");
    }
}
