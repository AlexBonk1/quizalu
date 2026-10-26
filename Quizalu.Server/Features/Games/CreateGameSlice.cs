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
            RuleFor(x => x.Options.Category).NotNull();
            RuleFor(x => x.Options.QuestionChunkSize).GreaterThan(0);
            RuleFor(x => x.Options.QuestionTimeLimit).GreaterThan(0);
            RuleFor(x => x.Options.MaxPlayers).InclusiveBetween(1, 100); // Более элегантная запись
        }
    }
    
    public async Task<ErrorOr<Response>> Handle(
        Request req,
        IDbConnectionService connectionService,
        IConnectionMultiplexer connectionMultiplexer, 
        HybridCache cache, // Инжектим HybridCache
        Guid ownerId,
        CancellationToken ct)
    {
        var redisDb = connectionMultiplexer.GetDatabase();
        
        // 1. Создаем сущность (она в статусе Lobby)
        var game = GameRoom.Create(req.Title, ownerId);
        game.UpdateOptions(req.Options);
        

        var cacheKey = $"questions:category:{req.Options.Category.Id}";
        var questions = await cache.GetOrCreateAsync(cacheKey, async cancelToken => 
        {
            using var conn = await connectionService.CreateConnectionAsync();
            const string sql = "SELECT * FROM questions WHERE category_id = @CategoryId";
            var result = await conn.QueryAsync<Question>(sql, new { CategoryId = req.Options.Category.Id });
            return result.ToList();
        }, cancellationToken: ct);

        var selectedQuestions = questions.OrderBy(x => Guid.NewGuid()).Take(req.Options.QuestionChunkSize);

        var timeToLive = TimeSpan.FromHours(3);

        var questionJson = System.Text.Json.JsonSerializer.Serialize(selectedQuestions);
        await redisDb.StringSetAsync(RedisKeys.Questions(game.Id), questionJson, timeToLive); 

        var lobbyEntries = new[]
        {
            new HashEntry("title", req.Title),
            new HashEntry("category_id", req.Options.Category.Id.ToString()),
            new HashEntry("max_players", req.Options.MaxPlayers),
            new HashEntry("current_players", 1),
            new HashEntry("status", "Lobby")
        };
        await redisDb.HashSetAsync(RedisKeys.LobbySettings(game.Id), lobbyEntries);
        await redisDb.KeyExpireAsync(RedisKeys.LobbySettings(game.Id), timeToLive);

        await redisDb.SetAddAsync(RedisKeys.Lobbies, game.Id.ToString());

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

            var res = await Handle(req, connectionService, connectionMultiplexer, cache, ownerId, ct);
            
            return res.ToResult(data => Results.Ok(data)); 
        })
        .AddEndpointFilter<ValidationFilter<Request>>();
        // .RequireAuthorization(); // Эндпоинт доступен только залогиненным
    }
}