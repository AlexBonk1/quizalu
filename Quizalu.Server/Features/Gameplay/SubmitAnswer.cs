using Dapper;
using ErrorOr;
using Microsoft.AspNetCore.SignalR;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Domain;
using Quizalu.Server.Domain.Services;
using Quizalu.Server.Extensions;
using StackExchange.Redis;

namespace Quizalu.Server.Features.Gameplay;

public class SubmitAnswer
{
    public record Request(Guid GameId, string Answer);
    public class Handler
    {
        private readonly IDbConnectionService _db;
        private readonly IConnectionMultiplexer _redis;
        private readonly IHubContext<GameHub> _hubContext;
        private readonly ILogger<Handler> logger;
        public Handler(IDbConnectionService db, IConnectionMultiplexer redis, IHubContext<GameHub> hubContext, ILogger<Handler> logger)
        {
            _db = db;
            _redis = redis;
            _hubContext = hubContext;
            this.logger = logger;
        }

        public async Task<ErrorOr<object>> HandleAsync(Request req, Guid userId, CancellationToken ct)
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

            string status = "Lobby";
            string categoryIdStr = string.Empty;
            int currentIndex = 0;
            int globalRoundNumber = 1;
            int chunkSizeFetched = 10;
            int hintSentCount = 0;
            int timeLimitSeconds = 45;
            int difficulty = 0;
            bool isFinite = true;
            Guid questionId = Guid.Empty;

            foreach (var field in lobbyHash)
            {
                if (field.Name == "status")
                {
                    status = field.Value.ToString();
                }
                else if (field.Name == "category_id")
                {
                    categoryIdStr = field.Value.ToString();
                }
                else if (field.Name == "current_question_index" && field.Value.TryParse(out int ci))
                {
                    currentIndex = ci;
                }
                else if (field.Name == "global_round_number" && field.Value.TryParse(out int gr) && gr > 0)
                {
                    globalRoundNumber = gr;
                }
                else if (field.Name == "question_chunk_size" && field.Value.TryParse(out int cs) && cs > 0)
                {
                    chunkSizeFetched = cs;
                }
                else if (field.Name == "hint_sent_count" && field.Value.TryParse(out int hc))
                {
                    hintSentCount = hc;
                }
                else if (field.Name == "question_time_limit" && field.Value.TryParse(out int tl) && tl > 0)
                {
                    timeLimitSeconds = tl;
                }
                else if (field.Name == "difficulty" && field.Value.TryParse(out int diff))
                {
                    difficulty = diff;
                }
                else if (field.Name == "is_finite")
                {
                    var finStr = field.Value.ToString();
                    isFinite = !string.Equals(finStr, "false", StringComparison.OrdinalIgnoreCase) && finStr != "0";
                }
                else if (field.Name == "question_id" && Guid.TryParse(field.Value.ToString(), out var qid))
                {
                    questionId = qid;
                }
            }

            if (!string.Equals(status, "InProgress", StringComparison.OrdinalIgnoreCase) && 
                !string.Equals(status, "NeedsMoreQuestions", StringComparison.OrdinalIgnoreCase))
            {
                return Error.Validation(description: "Game is not in progress.");
            }

            var questionsKey = RedisKeys.Questions(req.GameId);
            var questionIdStr = await redisDb.ListGetByIndexAsync(questionsKey, currentIndex);
            if (!questionIdStr.HasValue || !Guid.TryParse(questionIdStr.ToString(), out var currentQuestionGuid))
            {
                return Error.NotFound(description: "Active question not found.");
            }

            using var connection = await _db.CreateConnectionAsync();
            const string sql = @"SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE id = @Id";
            var question = await connection.QueryFirstOrDefaultAsync<Question>(sql, new { Id = currentQuestionGuid });

            if (question == null)
            {
                return Error.NotFound(description: "Question not found in database.");
            }

            var normalizer = new AnswerNormalizerService();
            var checker = new AnswerCheckerService();

            var normalizedSubmitted = normalizer.Normalize(req.Answer);
            logger.LogInformation("Normalized submitted answer: {NormalizedSubmitted}", normalizedSubmitted);
            var normalizedCorrect = normalizer.Normalize(question.Answer);
            logger.LogInformation("Normalized correct answer: {NormalizedCorrect}", normalizedCorrect);
            bool isCorrect = checker.CheckAnswer(normalizedCorrect, normalizedSubmitted, normalizer);
            logger.LogInformation("Answer correctness: {IsCorrect}", isCorrect);
            if (!isCorrect)
            {
                return new { IsCorrect = false, PointsAwarded = 0 };
            }

            // Scoring: before 1st hint = +6, after 1st = +5, after 2nd = +3, after 3rd = +1
            int pointsAwarded = hintSentCount switch
            {
                0 => 6,
                1 => 5,
                2 => 3,
                _ => 1
            };
            var scoresKey = RedisKeys.Scores(req.GameId);
            await redisDb.SortedSetIncrementAsync(scoresKey, userId.ToString(), pointsAwarded);

            await _hubContext.Clients.Group(req.GameId.ToString()).SendAsync("ScoreUpdated", new
            {
                UserId = userId,
                PointsAwarded = pointsAwarded
            }, ct);

            await _hubContext.Clients.Group(req.GameId.ToString()).SendAsync("RoundEnded", new
            {
                CorrectAnswer = question.Answer,
                WinnerUserId = userId,
                PointsAwarded = pointsAwarded,
                TimedOut = false
            }, ct);

            currentIndex++;
            globalRoundNumber++;
            long totalQuestions = await redisDb.ListLengthAsync(questionsKey);

            if (currentIndex >= totalQuestions)
            {
                if (!isFinite)
                {
                    // Endless mode: load a fresh shuffled chunk from DB
                    var chunkSql = "SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE status = 'approved'";
                    var dp = new DynamicParameters();
                    if (Guid.TryParse(categoryIdStr, out var catId) && catId != Guid.Empty)
                    {
                        chunkSql += " AND category_id = @CategoryId";
                        dp.Add("CategoryId", catId);
                    }
                    if (difficulty == 1) chunkSql += " AND difficulty BETWEEN 1 AND 3";
                    else if (difficulty == 2) chunkSql += " AND difficulty BETWEEN 4 AND 7";
                    else if (difficulty == 3) chunkSql += " AND difficulty BETWEEN 8 AND 10";

                    var pool = (await connection.QueryAsync<Question>(chunkSql, dp)).ToList();
                    if (pool.Count > 1)
                    {
                        pool = pool.Where(q => q.Id != currentQuestionGuid).ToList();
                    }

                    var nextChunk = pool.OrderBy(_ => Random.Shared.Next()).Take(Math.Max(1, chunkSizeFetched)).ToList();
                    if (nextChunk.Any())
                    {
                        await redisDb.KeyDeleteAsync(questionsKey);
                        foreach (var q in nextChunk)
                        {
                            await redisDb.ListRightPushAsync(questionsKey, q.Id.ToString());
                        }
                        currentIndex = 0;
                        totalQuestions = nextChunk.Count;
                        status = "InProgress";
                    }
                    else
                    {
                        status = "Finished";
                    }
                }
                else
                {
                    status = "Finished";
                }
            }

            string nextQuestionIdStr = string.Empty;
            Question? nextQuestion = null;

            if (status == "InProgress")
            {
                var nextQVal = await redisDb.ListGetByIndexAsync(questionsKey, currentIndex);
                if (nextQVal.HasValue && Guid.TryParse(nextQVal.ToString(), out var nextQId))
                {
                    nextQuestionIdStr = nextQId.ToString();
                    const string nextSql = @"SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE id = @Id";
                    nextQuestion = await connection.QueryFirstOrDefaultAsync<Question>(nextSql, new { Id = nextQId });
                }
            }

            var nextStartedAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 4000;
            await redisDb.HashSetAsync(lobbySettingsKey, [
                new HashEntry("status", status),
                new HashEntry("current_question_index", currentIndex),
                new HashEntry("global_round_number", globalRoundNumber),
                new HashEntry("question_id", nextQuestionIdStr),
                new HashEntry("question_started_at", nextStartedAtMs),
                new HashEntry("hint_sent_count", 0)
            ]);

            if (nextQuestion != null)
            {
                await _hubContext.Clients.Group(req.GameId.ToString()).SendAsync("QuestionReceived",
                    new JoinGame.QuestionDto(
                        globalRoundNumber,
                        nextQuestion.Text,
                        null,
                        isFinite ? (int)totalQuestions : 0,
                        nextStartedAtMs,
                        timeLimitSeconds,
                        null,
                        nextQuestion.Id), ct);
            }
            else if (status == "Finished")
            {
                await _hubContext.Clients.Group(req.GameId.ToString()).SendAsync("GameEnded", ct);
            }

            return new { IsCorrect = true, PointsAwarded = pointsAwarded };
        }
    }
}