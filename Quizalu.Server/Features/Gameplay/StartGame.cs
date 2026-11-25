using Dapper;
using ErrorOr;
using Microsoft.AspNetCore.SignalR;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Domain;
using Quizalu.Server.Extensions;
using StackExchange.Redis;

namespace Quizalu.Server.Features.Gameplay;

public class StartGame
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

        public async Task<ErrorOr<Question>> HandleAsync(Request req, Guid userId, CancellationToken ct)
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

            string ownerIdStr = string.Empty;
            string categoryIdStr = string.Empty;
            string status = "Lobby";
            int chunkSizeFetched = 1000;
            int difficulty = 0;

            foreach (var field in lobbyHash)
            {
                if (field.Name == "owner_id")
                {
                    ownerIdStr = field.Value.ToString();
                }
                else if (field.Name == "category_id")
                {
                    categoryIdStr = field.Value.ToString();
                }
                else if (field.Name == "status")
                {
                    status = field.Value.ToString();
                }
                else if (field.Name == "question_chunk_size" && field.Value.TryParse(out int cs))
                {
                    chunkSizeFetched = cs;
                }
                else if (field.Name == "difficulty" && field.Value.TryParse(out int diff))
                {
                    difficulty = diff;
                }
            }

            if (!Guid.TryParse(ownerIdStr, out var ownerId) || ownerId != userId)
            {
                return Error.Forbidden(description: "Only the owner can start the game.");
            }

            if (!string.Equals(status, "Lobby", StringComparison.OrdinalIgnoreCase))
            {
                return Error.Validation(description: "Game has already started or finished.");
            }

            using var connection = await _db.CreateConnectionAsync();
            var sqlBuilder = "SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE status = 'approved'";
            var dp = new DynamicParameters();

            if (Guid.TryParse(categoryIdStr, out var categoryId) && categoryId != Guid.Empty)
            {
                sqlBuilder += " AND category_id = @CategoryId";
                dp.Add("CategoryId", categoryId);
            }

            if (difficulty == 1)
                sqlBuilder += " AND difficulty BETWEEN 1 AND 3";
            else if (difficulty == 2)
                sqlBuilder += " AND difficulty BETWEEN 4 AND 7";
            else if (difficulty == 3)
                sqlBuilder += " AND difficulty BETWEEN 8 AND 10";

            var allCategoryQuestions = (await connection.QueryAsync<Question>(sqlBuilder, dp)).ToList();
            if (!allCategoryQuestions.Any() && difficulty != 0)
            {
                // Fallback without difficulty restriction if too narrow
                var fallbackSql = Guid.TryParse(categoryIdStr, out var fbCat) && fbCat != Guid.Empty
                    ? "SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE status = 'approved' AND category_id = @CategoryId"
                    : "SELECT id, body AS text, main_answer AS answer, main_answer AS normalizedanswer FROM questions WHERE status = 'approved'";
                allCategoryQuestions = (await connection.QueryAsync<Question>(fallbackSql, dp)).ToList();
            }

            var questionsList = allCategoryQuestions
                .OrderBy(_ => Random.Shared.Next())
                .Take(chunkSizeFetched)
                .ToList();

            if (!questionsList.Any())
            {
                return Error.NotFound(description: "No questions found for this category.");
            }

            var questionsKey = RedisKeys.Questions(req.GameId);
            await redisDb.KeyDeleteAsync(questionsKey);

            foreach (var q in questionsList)
            {
                await redisDb.ListRightPushAsync(questionsKey, q.Id.ToString());
            }

            var startedAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            await redisDb.HashSetAsync(lobbySettingsKey, [
                new HashEntry("status", "InProgress"),
                new HashEntry("match_id", Guid.NewGuid().ToString()),
                new HashEntry("current_question_index", 0),
                new HashEntry("global_round_number", 1),
                new HashEntry("question_id", questionsList[0].Id.ToString()),
                new HashEntry("question_started_at", startedAtMs),
                new HashEntry("hint_sent_count", 0),
                new HashEntry("total_questions", questionsList.Count)
            ]);

            return questionsList.First();
        }
    }
}