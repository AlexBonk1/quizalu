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
            }

            if (!string.Equals(status, "InProgress", StringComparison.OrdinalIgnoreCase) && 
                !string.Equals(status, "NeedsMoreQuestions", StringComparison.OrdinalIgnoreCase))
            {
                return Error.Validation(description: "Game is not in progress.");
            }

            var questionsKey = RedisKeys.Questions(req.GameId);
            var questionIdStr = await redisDb.ListGetByIndexAsync(questionsKey, currentIndex);
            if (!questionIdStr.HasValue || !Guid.TryParse(questionIdStr.ToString(), out var currentQuestionGuid) || currentQuestionGuid != req.QuestionId)
            {
                return Error.NotFound(description: "Active question not found or mismatch.");
            }

            using var connection = await _db.CreateConnectionAsync();
            const string sql = @"SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE id = @Id";
            var question = await connection.QueryFirstOrDefaultAsync<Question>(sql, new { Id = req.QuestionId });

            if (question == null)
            {
                return Error.NotFound(description: "Question not found in database.");
            }

            var normalizer = new AnswerNormalizerService();
            var checker = new AnswerCheckerService();

            var normalizedSubmitted = normalizer.Normalize(req.Answer);
            var normalizedCorrect = normalizer.Normalize(question.Answer);

            bool isCorrect = checker.CheckAnswer(normalizedCorrect, normalizedSubmitted, normalizer);

            if (!isCorrect)
            {
                return new { IsCorrect = false, PointsAwarded = 0 };
            }

            int pointsAwarded = question.Cost > 0 ? question.Cost : 5;
            var scoresKey = RedisKeys.Scores(req.GameId);
            await redisDb.SortedSetIncrementAsync(scoresKey, userId.ToString(), pointsAwarded);

            currentIndex++;
            long totalQuestions = await redisDb.ListLengthAsync(questionsKey);

            if (currentIndex >= totalQuestions)
            {
                if (Guid.TryParse(categoryIdStr, out var categoryId))
                {
                    const string chunkSql = @"SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE category_id = @CategoryId AND id != @CurrentId LIMIT @Limit";
                    var nextQuestions = (await connection.QueryAsync<Question>(chunkSql, new { CategoryId = categoryId, CurrentId = req.QuestionId, Limit = chunkSizeFetched })).ToList();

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

            await redisDb.HashSetAsync(lobbySettingsKey, [
                new HashEntry("status", status),
                new HashEntry("current_question_index", currentIndex)
            ]);

            return new { IsCorrect = true, PointsAwarded = pointsAwarded };
        }
    }
}