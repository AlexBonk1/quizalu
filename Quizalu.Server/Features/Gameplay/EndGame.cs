using Microsoft.AspNetCore.SignalR;
using Quizalu.Server.Abstractions;
using StackExchange.Redis;

namespace Quizalu.Server.Features.Gameplay;

public class EndGame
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

        public async Task HandleAsync(Request req, Guid userId, CancellationToken ct)
        {
            // Отключает всех пользователей, инициализирует подсчет в БД
            throw new NotImplementedException();
        }
    }
}
