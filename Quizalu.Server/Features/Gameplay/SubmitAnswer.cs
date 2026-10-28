using Microsoft.AspNetCore.SignalR;
using Quizalu.Server.Abstractions;
using StackExchange.Redis;

namespace Quizalu.Server.Features.Gameplay;

public class SubmitAnswer
{
    public record Request(Guid GameId, Guid QuestionId, string Answer);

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
            // 1. Проверяем ответ в БД
            // 2. Начисляем очки в Redis ZSet
            // 3. Рассылаем результат через _hubContext
            await Task.CompletedTask;
        }
    }
}