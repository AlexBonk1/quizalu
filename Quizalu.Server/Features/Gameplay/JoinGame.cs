using ErrorOr;
using Microsoft.AspNetCore.SignalR;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Extensions;
using StackExchange.Redis;

namespace Quizalu.Server.Features.Gameplay;

public class JoinGame
{
    public record Request(Guid GameId);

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

            int maxPlayers = 0;
            string status = "Lobby";

            foreach (var field in lobbyHash)
            {
                if (field.Name == "max_players" && field.Value.TryParse(out int mp))
                {
                    maxPlayers = mp;
                }
                else if (field.Name == "status")
                {
                    status = field.Value.ToString();
                }
            }

            if (!string.Equals(status, "Lobby", StringComparison.OrdinalIgnoreCase))
            {
                return Error.Validation(description: "Game has already started or ended.");
            }

            var scoresKey = RedisKeys.Scores(req.GameId);
            bool alreadyMember = await redisDb.SortedSetRankAsync(scoresKey, userId.ToString()).ContinueWith(t => t.Result.HasValue, ct);

            if (!alreadyMember)
            {
                long totalPlayersInSet = await redisDb.SortedSetLengthAsync(scoresKey);
                if (totalPlayersInSet >= maxPlayers)
                {
                    return Error.Validation(description: "Game room is full.");
                }

                await redisDb.SortedSetAddAsync(scoresKey, userId.ToString(), 0);
                await redisDb.HashIncrementAsync(lobbySettingsKey, "current_players", 1);
            }

            return Result.Success;
        }
    }
}