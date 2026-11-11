using Microsoft.AspNetCore.SignalR;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Domain;
using Quizalu.Server.Features.Gameplay;
using StackExchange.Redis;
using Dapper;

namespace Quizalu.Server.Services;

public class GameHintBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<GameHintBackgroundService> _logger;

    public GameHintBackgroundService(IServiceScopeFactory scopeFactory, ILogger<GameHintBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("GameHintBackgroundService запущен.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckAndSendHintsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при проверке и отправке подсказок.");
            }

            await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
        }
    }

    private async Task CheckAndSendHintsAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var redis = scope.ServiceProvider.GetRequiredService<IConnectionMultiplexer>();
        var db = scope.ServiceProvider.GetRequiredService<IDbConnectionService>();
        var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<GameHub>>();

        var redisDb = redis.GetDatabase();
        var lobbyIds = await redisDb.SetMembersAsync(RedisKeys.Lobbies);

        foreach (var lobbyIdVal in lobbyIds)
        {
            if (!Guid.TryParse(lobbyIdVal.ToString(), out var gameId)) continue;

            var settingsKey = RedisKeys.LobbySettings(gameId);
            var hashEntries = await redisDb.HashGetAllAsync(settingsKey);
            if (hashEntries.Length == 0) continue;

            var dict = hashEntries.ToDictionary(x => x.Name.ToString(), x => x.Value.ToString(), StringComparer.OrdinalIgnoreCase);

            if (!dict.TryGetValue("status", out var status) || status != "InProgress") continue;
            if (!dict.TryGetValue("question_id", out var qIdStr) || !Guid.TryParse(qIdStr, out var questionId)) continue;
            if (!dict.TryGetValue("question_started_at", out var startedAtStr) || !long.TryParse(startedAtStr, out var startedAtMs)) continue;
            if (!dict.TryGetValue("question_time_limit", out var timeLimitStr) || !int.TryParse(timeLimitStr, out var questionTimeLimit)) questionTimeLimit = 30;
            if (!dict.TryGetValue("hint_sent_count", out var hintCountStr) || !int.TryParse(hintCountStr, out var hintCount)) hintCount = 0;

            var elapsedSeconds = (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - startedAtMs) / 1000.0;
            
            int hintInterval = Math.Max(5, questionTimeLimit / 5); 
            int expectedHints = Math.Min(4, (int)(elapsedSeconds / hintInterval));

            if (expectedHints > hintCount)
            {
                using var connection = await db.CreateConnectionAsync();
                const string sql = @"SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE id = @Id";
                var question = await connection.QueryFirstOrDefaultAsync<Question>(sql, new { Id = questionId });

                if (question != null)
                {
                    var questionState = new ActiveQuestionState(question.Answer, question.NormalizedAnswer, question.Cost);
                    
                    string currentHint = "";
                    for (int i = 0; i <= expectedHints; i++)
                    {
                        currentHint = questionState.GetHint();
                    }

                    // Обновляем счетчик отправленных подсказок в Redis
                    await redisDb.HashSetAsync(settingsKey, new HashEntry[] { new("hint_sent_count", expectedHints) });

                    // Отправляем подсказку в SignalR группу
                    await hubContext.Clients.Group(gameId.ToString()).SendAsync("HintReceived", new
                    {
                        HintNumber = expectedHints,
                        HintText = currentHint
                    }, ct);
                }
            }
        }
    }
}