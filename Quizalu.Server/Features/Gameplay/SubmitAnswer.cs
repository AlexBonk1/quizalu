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
            int chunkSizeFetched = 1000;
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
                else if (field.Name == "question_chunk_size" && field.Value.TryParse(out int cs))
                {
                    chunkSizeFetched = cs;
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

            int pointsAwarded = question.Cost > 0 ? question.Cost : 5;
            var scoresKey = RedisKeys.Scores(req.GameId);
            await redisDb.SortedSetIncrementAsync(scoresKey, userId.ToString(), pointsAwarded);

            await _hubContext.Clients.Group(req.GameId.ToString()).SendAsync("ScoreUpdated", new 
            { 
                UserId = userId, 
                PointsAwarded = pointsAwarded 
            }, ct);

            currentIndex++;
            long totalQuestions = await redisDb.ListLengthAsync(questionsKey);

            if (currentIndex >= totalQuestions)
            {
                if (Guid.TryParse(categoryIdStr, out var categoryId))
                {
                    const string chunkSql = @"SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE category_id = @CategoryId AND id != @CurrentId LIMIT @Limit";
                    var nextQuestions = (await connection.QueryAsync<Question>(chunkSql, new { CategoryId = categoryId, CurrentId = currentQuestionGuid, Limit = chunkSizeFetched })).ToList();

                    if (nextQuestions.Any())
                    {
                        await redisDb.KeyDeleteAsync(questionsKey);
                        foreach (var q in nextQuestions)
                        {
                            await redisDb.ListRightPushAsync(questionsKey, q.Id.ToString());
                        }
                        currentIndex = 0;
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

            await redisDb.HashSetAsync(lobbySettingsKey, [
                new HashEntry("status", status),
                new HashEntry("current_question_index", currentIndex),
                new HashEntry("question_id", nextQuestionIdStr)
            ]);

            if (nextQuestion != null)
            {
                await _hubContext.Clients.Group(req.GameId.ToString()).SendAsync("QuestionReceived", new 
                { 
                    nextQuestion.Id, 
                    nextQuestion.Text 
                }, ct);
            }
            else if (status == "Finished")
            {
                await _hubContext.Clients.Group(req.GameId.ToString()).SendAsync("GameEnded", ct);
            }

            return new { IsCorrect = true, PointsAwarded = pointsAwarded };
        }
    }
}