using Dapper;
using ErrorOr;
using FluentValidation;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Domain;
using Quizalu.Server.Extensions;
using StackExchange.Redis;
using Microsoft.Extensions.Caching.Hybrid; // Для HybridCache
using System.Security.Claims; // Для получения ID юзера

namespace Quizalu.Server.Features.Games;

public class CreateGameSlice : IEndpoint
{
    public record Request(string Title, RoomOptions Options);
    public record Response(Guid GameId);

    public class RequestValidator : AbstractValidator<Request>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Title).NotEmpty();
            RuleFor(x => x.Options).NotNull();
            RuleFor(x => x.Options.CategoryId);
            RuleFor(x => x.Options.QuestionChunkSize).GreaterThan(0);
            RuleFor(x => x.Options.QuestionTimeLimit).GreaterThan(0);
            RuleFor(x => x.Options.MaxPlayers).InclusiveBetween(1, 100); // Более элегантная запись
        }
    }
    public async Task<ErrorOr<Response>> Handle(
        Request req,
        IConnectionMultiplexer connectionMultiplexer, 
        Guid ownerId,
        CancellationToken ct)
    {
        var redisDb = connectionMultiplexer.GetDatabase();

        var existingGameId = await FindActiveGameIdByOwnerAsync(connectionMultiplexer, ownerId);
        if (existingGameId.HasValue)
        {
            return new Response(existingGameId.Value); // Возвращаем ID существующей активной игры
        }
        
        var game = GameRoom.Create(req.Title, ownerId);
        game.UpdateOptions(req.Options);
    

        var lobbyEntries = new[]
        {
            new HashEntry("title", req.Title),
            new HashEntry("category_id", req.Options.CategoryId.HasValue && req.Options.CategoryId.Value != Guid.Empty ? req.Options.CategoryId.Value.ToString() : string.Empty),
            new HashEntry("max_players", req.Options.MaxPlayers),
            new HashEntry("current_players", 1),
            new HashEntry("status", "Lobby"),
            new HashEntry("owner_id", ownerId.ToString()),
            new HashEntry("is_finite", req.Options.FiniteQuestions ? "true" : "false"),
            new HashEntry("question_time_limit", req.Options.QuestionTimeLimit),
            new HashEntry("question_chunk_size", req.Options.QuestionChunkSize),
            new HashEntry("difficulty", req.Options.Difficulty)
        };

        var timeToLive = TimeSpan.FromHours(4); // Время жизни лобби в Redis
        await redisDb.HashSetAsync(RedisKeys.LobbySettings(game.Id), lobbyEntries);
        await redisDb.KeyExpireAsync(RedisKeys.LobbySettings(game.Id), timeToLive);

        await redisDb.SetAddAsync(RedisKeys.Lobbies, game.Id.ToString());

        // Добавляем владельца в список игроков
        var playersKey = RedisKeys.Scores(game.Id); 
        await redisDb.SortedSetAddAsync(playersKey, ownerId.ToString(), 0);

        await redisDb.KeyExpireAsync(playersKey, timeToLive);
        return new Response(game.Id);
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/games", async (
            Request req, 
            IDbConnectionService connectionService, 
            IConnectionMultiplexer connectionMultiplexer,
            HybridCache cache,
            ClaimsPrincipal user, // Получаем юзера из токена
            CancellationToken ct) => // Получаем токен отмены
        {

            var ownerIdString = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var ownerId = ownerIdString != null ? Guid.Parse(ownerIdString) : Guid.NewGuid();

            var res = await Handle(req, connectionMultiplexer, ownerId, ct);
            
            return res.ToResult(data => Results.Ok(data)); 
        })
        .AddEndpointFilter<ValidationFilter<Request>>()
        .RequireAuthorization(); // Эндпоинт доступен только залогиненным
    }


    public async Task<Guid?> FindActiveGameIdByOwnerAsync(IConnectionMultiplexer redis, Guid ownerId)
{
    var redisDb = redis.GetDatabase();

    // Получаем все ID игр из глобального множества лобби
    var lobbyIds = await redisDb.SetMembersAsync(RedisKeys.Lobbies);

    foreach (var lobbyIdVal in lobbyIds)
    {
        if (Guid.TryParse(lobbyIdVal.ToString(), out var gameId))
        {
            var settingsKey = RedisKeys.LobbySettings(gameId);
            
            // Читаем owner_id из хеша настроек лобби
            var ownerIdStr = await redisDb.HashGetAsync(settingsKey, "owner_id");
            var statusStr = await redisDb.HashGetAsync(settingsKey, "status");

            // Проверяем совпадение владельца и статус (например, что игра еще не завершена)
            if (ownerIdStr.HasValue && Guid.TryParse(ownerIdStr.ToString(), out var storedOwnerId))
            {
                if (storedOwnerId == ownerId && statusStr != "Finished")
                {
                    return gameId; // Нашли активную игру создателя
                }
            }
        }
    }

    return null; // Игра не найдена
}
}