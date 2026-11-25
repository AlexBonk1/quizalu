using ErrorOr;
using Microsoft.AspNetCore.SignalR;
using Quizalu.Server.Abstractions;
using StackExchange.Redis;

namespace Quizalu.Server.Features.Gameplay;

public class KickUser
{
    public record Request(Guid GameId, Guid TargetUserId);

    public class Handler
    {
        private readonly IDbConnectionService _db;
        private readonly IConnectionMultiplexer _redis;
        private readonly IHubContext<GameHub> _hubContext;

        public Handler(IDbConnectionService db, IConnectionMultiplexer redis, IHubContext<GameHub> hubContext)
        {
            _db = db;
            _redis = redis;
            _hubContext = hubContext;
        }

        public async Task<ErrorOr<Success>> HandleAsync(Request req, Guid userId, CancellationToken ct)
        {
            var redisDb = _redis.GetDatabase();

            if (userId == Guid.Empty)
            {
                return Error.Unauthorized(description: "User is not authorized.");
            }

            var lobbySettingsKey = RedisKeys.LobbySettings(req.GameId);
            var lobbyExists = await redisDb.KeyExistsAsync(lobbySettingsKey);
            if (!lobbyExists)
            {
                return Error.NotFound(description: "Game room not found.");
            }

            var lobbyHash = await redisDb.HashGetAllAsync(lobbySettingsKey);
            if (lobbyHash == null || lobbyHash.Length == 0)
            {
                return Error.NotFound(description: "Game room settings not found.");
            }

            string ownerIdStr = string.Empty;
            foreach (var field in lobbyHash)
            {
                if (field.Name == "owner_id")
                {
                    ownerIdStr = field.Value.ToString();
                    break;
                }
            }

            if (!Guid.TryParse(ownerIdStr, out var ownerId) || ownerId != userId)
            {
                return Error.Forbidden(description: "Only the owner can kick users.");
            }

            if (req.TargetUserId == userId)
            {
                return Error.Validation(description: "You cannot kick yourself.");
            }

            var scoresKey = RedisKeys.Scores(req.GameId);
            bool isMember = await redisDb.SortedSetRankAsync(scoresKey, req.TargetUserId.ToString()).ContinueWith(t => t.Result.HasValue, ct);

            if (!isMember)
            {
                return Error.NotFound(description: "Target user is not in the game room.");
            }

            await redisDb.SortedSetRemoveAsync(scoresKey, req.TargetUserId.ToString());
            await redisDb.HashDecrementAsync(lobbySettingsKey, "current_players", 1);

            return Result.Success;
        }
    }
}



