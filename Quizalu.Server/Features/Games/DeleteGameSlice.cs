using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Features.Gameplay;
using StackExchange.Redis;

namespace Quizalu.Server.Features.Games;

public class DeleteGameSlice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("/api/games/{id:guid}", async (
            Guid id,
            IConnectionMultiplexer redis,
            IHubContext<GameHub> hubContext,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var userIdStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value;
            if (!Guid.TryParse(userIdStr, out var userId))
                return Results.Unauthorized();

            var redisDb = redis.GetDatabase();
            var settingsKey = RedisKeys.LobbySettings(id);
            var exists = await redisDb.KeyExistsAsync(settingsKey);
            if (!exists)
                return Results.NotFound(new { message = "Комната не найдена." });

            var ownerIdStr = await redisDb.HashGetAsync(settingsKey, "owner_id");
            bool isOwner = ownerIdStr.HasValue && Guid.TryParse(ownerIdStr.ToString(), out var ownerId) && ownerId == userId;
            bool isAdmin = user.IsInRole("admin");

            if (!isOwner && !isAdmin)
                return Results.Forbid();

            await redisDb.SetRemoveAsync(RedisKeys.Lobbies, id.ToString());
            await redisDb.KeyDeleteAsync(settingsKey);
            await redisDb.KeyDeleteAsync(RedisKeys.Scores(id));
            await redisDb.KeyDeleteAsync(RedisKeys.Questions(id));

            await hubContext.Clients.Group(id.ToString()).SendAsync("GameEnded", ct);

            return Results.NoContent();
        })
        .RequireAuthorization()
        .WithTags("Games");
    }
}
