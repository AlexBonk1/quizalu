using Dapper;
using ErrorOr;
using Microsoft.AspNetCore.SignalR;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Extensions;
using StackExchange.Redis;

namespace Quizalu.Server.Features.Gameplay;


public class JoinGame
{
    public record Request(Guid GameId);
    public record QuestionDto(
        int QuestionNumber,
        string Text,
        string? Answer = null,
        int TotalQuestions = 10,
        long? StartedAtUnixMs = null,
        int TimeLimitSeconds = 45,
        string? CurrentHint = null,
        Guid? QuestionId = null);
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

        public async Task<ErrorOr<QuestionDto?>> HandleAsync(Request req, Guid userId, CancellationToken ct)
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
            Guid questionId = Guid.Empty;
            int currentIndex = 0;
            int globalRoundNumber = 0;
            bool isFinite = true;
            long? startedAtMs = null;
            int timeLimitSeconds = 45;
            int hintSentCount = 0;
            int totalQuestions = 10;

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
                else if (field.Name == "question_id" && Guid.TryParse(field.Value.ToString(), out var qid))
                {
                    questionId = qid;
                }
                else if (field.Name == "current_question_index" && field.Value.TryParse(out int ci))
                {
                    currentIndex = ci;
                }
                else if (field.Name == "global_round_number" && field.Value.TryParse(out int gr))
                {
                    globalRoundNumber = gr;
                }
                else if (field.Name == "is_finite")
                {
                    var finStr = field.Value.ToString();
                    isFinite = !string.Equals(finStr, "false", StringComparison.OrdinalIgnoreCase) && finStr != "0";
                }
                else if (field.Name == "question_started_at" && field.Value.TryParse(out long sa))
                {
                    startedAtMs = sa;
                }
                else if (field.Name == "question_time_limit" && field.Value.TryParse(out int tl) && tl > 0)
                {
                    timeLimitSeconds = tl;
                }
                else if (field.Name == "hint_sent_count" && field.Value.TryParse(out int hc))
                {
                    hintSentCount = hc;
                }
                else if (field.Name == "total_questions" && field.Value.TryParse(out int tq) && tq > 0)
                {
                    totalQuestions = tq;
                }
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

            if (string.Equals(status, "Lobby", StringComparison.OrdinalIgnoreCase))
            {
                return (QuestionDto?)null;
            }

            QuestionDto? currentQuestionResponse = null;
            if (string.Equals(status, "InProgress", StringComparison.OrdinalIgnoreCase) && questionId != Guid.Empty)
            {
                using var connection = await _db.CreateConnectionAsync();
                const string sql = @"SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE id = @Id";
                var question = await connection.QueryFirstOrDefaultAsync<Domain.Question>(sql, new { Id = questionId });
                
                if (question != null)
                {
                    string? currentHint = hintSentCount > 0
                        ? Services.GameHintBackgroundService.BuildDeterministicHint(req.GameId, questionId, question.Answer, hintSentCount)
                        : null;
                    currentQuestionResponse = new QuestionDto(
                        globalRoundNumber > 0 ? globalRoundNumber : currentIndex + 1,
                        question.Text,
                        null,
                        isFinite ? totalQuestions : 0,
                        startedAtMs,
                        timeLimitSeconds,
                        currentHint,
                        question.Id);
                }
            }

            return currentQuestionResponse;
        }
    }
}
