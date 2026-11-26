using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Features.Questions;

public class QuestionsCrud : IEndpoint
{
    public record QuestionRowDto
    {
        public Guid Id { get; init; }
        public Guid CategoryId { get; init; }
        public string CategoryName { get; init; } = string.Empty;
        public string Text { get; init; } = string.Empty;
        public string Answer { get; init; } = string.Empty;
        public int Difficulty { get; init; } = 3;
        public string Status { get; init; } = "approved";
        public int Rating { get; init; }
    }

    public record SaveQuestionRequest(Guid CategoryId, string Text, string Answer, int Difficulty = 3);
    public record ImportQuestionsRequest(List<SaveQuestionRequest> Items);
    public record UpdateStatusRequest(string Status);
    public record VoteRequest(int VoteValue);

    public record PagedQuestionsResponse(List<QuestionRowDto> Items, int TotalCount, int Page, int PageSize);

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/questions", async (Guid? categoryId, string? status, string? search, int? page, int? pageSize, IDbConnectionService db) =>
        {
            int currentPage = Math.Max(1, page ?? 1);
            int currentSize = Math.Clamp(pageSize ?? 10, 1, 200);
            int offset = (currentPage - 1) * currentSize;

            using var conn = await db.CreateConnectionAsync();
            var whereSql = " WHERE 1=1";
            var param = new DynamicParameters();

            if (categoryId.HasValue && categoryId.Value != Guid.Empty)
            {
                whereSql += " AND q.category_id = @CategoryId";
                param.Add("CategoryId", categoryId.Value);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                whereSql += " AND q.status::text = @Status";
                param.Add("Status", status.Trim().ToLowerInvariant());
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                whereSql += " AND (q.body ILIKE @Search OR q.main_answer ILIKE @Search OR c.name ILIKE @Search)";
                param.Add("Search", $"%{search.Trim()}%");
            }

            var countSql = $@"
                SELECT COUNT(*)
                FROM questions q
                JOIN categories c ON c.id = q.category_id
                {whereSql}";
            var totalCount = await conn.ExecuteScalarAsync<int>(countSql, param);

            param.Add("Limit", currentSize);
            param.Add("Offset", offset);

            var dataSql = $@"
                SELECT q.id AS Id, q.category_id AS CategoryId, c.name AS CategoryName,
                       q.body AS Text, q.main_answer AS Answer, q.difficulty AS Difficulty,
                       q.status::text AS Status,
                       COALESCE((SELECT SUM(v.vote_value) FROM question_votes v WHERE v.question_id = q.id), 0) AS Rating
                FROM questions q
                JOIN categories c ON c.id = q.category_id
                {whereSql}
                ORDER BY q.id DESC
                LIMIT @Limit OFFSET @Offset";
            var rows = (await conn.QueryAsync<QuestionRowDto>(dataSql, param)).ToList();

            return Results.Ok(new PagedQuestionsResponse(rows, totalCount, currentPage, currentSize));
        })
        .RequireAuthorization(policy => policy.RequireRole("admin"))
        .WithTags("Questions");

        app.MapPost("/api/questions", async (SaveQuestionRequest req, IDbConnectionService db) =>
        {
            if (req.CategoryId == Guid.Empty || string.IsNullOrWhiteSpace(req.Text) || string.IsNullOrWhiteSpace(req.Answer))
                return Results.BadRequest(new { message = "Категория, текст вопроса и ответ обязательны." });

            using var conn = await db.CreateConnectionAsync();
            const string sql = @"
                INSERT INTO questions (category_id, difficulty, body, main_answer, status)
                VALUES (@CategoryId, @Difficulty, @Text, @Answer, 'approved')
                RETURNING id";
            var id = await conn.ExecuteScalarAsync<Guid>(sql, new
            {
                req.CategoryId,
                Difficulty = Math.Clamp(req.Difficulty, 1, 10),
                Text = req.Text.Trim(),
                Answer = req.Answer.Trim()
            });

            const string fetchSql = @"
                SELECT q.id AS Id, q.category_id AS CategoryId, c.name AS CategoryName,
                       q.body AS Text, q.main_answer AS Answer, q.difficulty AS Difficulty,
                       q.status::text AS Status, 0 AS Rating
                FROM questions q
                JOIN categories c ON c.id = q.category_id
                WHERE q.id = @Id";
            var created = await conn.QuerySingleAsync<QuestionRowDto>(fetchSql, new { Id = id });
            return Results.Ok(created);
        })
        .RequireAuthorization(policy => policy.RequireRole("admin"))
        .WithTags("Questions");

        app.MapPut("/api/questions/{id:guid}", async (Guid id, SaveQuestionRequest req, IDbConnectionService db) =>
        {
            if (req.CategoryId == Guid.Empty || string.IsNullOrWhiteSpace(req.Text) || string.IsNullOrWhiteSpace(req.Answer))
                return Results.BadRequest(new { message = "Категория, текст вопроса и ответ обязательны." });

            using var conn = await db.CreateConnectionAsync();
            const string sql = @"
                UPDATE questions
                SET category_id = @CategoryId, body = @Text, main_answer = @Answer, difficulty = @Difficulty
                WHERE id = @Id";
            var affected = await conn.ExecuteAsync(sql, new
            {
                Id = id,
                req.CategoryId,
                Text = req.Text.Trim(),
                Answer = req.Answer.Trim(),
                Difficulty = Math.Clamp(req.Difficulty, 1, 10)
            });

            if (affected == 0)
                return Results.NotFound(new { message = "Вопрос не найден." });

            const string fetchSql = @"
                SELECT q.id AS Id, q.category_id AS CategoryId, c.name AS CategoryName,
                       q.body AS Text, q.main_answer AS Answer, q.difficulty AS Difficulty,
                       q.status::text AS Status,
                       COALESCE((SELECT SUM(v.vote_value) FROM question_votes v WHERE v.question_id = q.id), 0) AS Rating
                FROM questions q
                JOIN categories c ON c.id = q.category_id
                WHERE q.id = @Id";
            var updated = await conn.QuerySingleAsync<QuestionRowDto>(fetchSql, new { Id = id });
            return Results.Ok(updated);
        })
        .RequireAuthorization(policy => policy.RequireRole("admin"))
        .WithTags("Questions");

        app.MapPost("/api/questions/{id:guid}/status", async (Guid id, UpdateStatusRequest req, IDbConnectionService db) =>
        {
            var normalized = req.Status?.Trim().ToLowerInvariant();
            if (normalized is not ("approved" or "review" or "rejected"))
                return Results.BadRequest(new { message = "Допустимые статусы: approved, review, rejected." });

            using var conn = await db.CreateConnectionAsync();
            var affected = await conn.ExecuteAsync(
                "UPDATE questions SET status = @Status::review_status WHERE id = @Id",
                new { Id = id, Status = normalized });

            return affected == 0 ? Results.NotFound() : Results.Ok(new { id, status = normalized });
        })
        .RequireAuthorization(policy => policy.RequireRole("admin"))
        .WithTags("Questions");

        app.MapPost("/api/questions/{id:guid}/vote", async (Guid id, VoteRequest req, ClaimsPrincipal user, IDbConnectionService db) =>
        {
            if (req.VoteValue is not (1 or -1))
                return Results.BadRequest(new { message = "Оценка должна быть 1 или -1." });

            var userIdStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value;
            if (!Guid.TryParse(userIdStr, out var userId))
                return Results.Unauthorized();

            using var conn = await db.CreateConnectionAsync();
            const string upsertSql = @"
                INSERT INTO question_votes (user_id, question_id, vote_value)
                VALUES (@UserId, @QuestionId, @VoteValue)
                ON CONFLICT (user_id, question_id)
                DO UPDATE SET vote_value = EXCLUDED.vote_value, created_at = CURRENT_TIMESTAMP";
            await conn.ExecuteAsync(upsertSql, new { UserId = userId, QuestionId = id, req.VoteValue });

            var totalRating = await conn.ExecuteScalarAsync<int>(
                "SELECT COALESCE(SUM(vote_value), 0) FROM question_votes WHERE question_id = @QuestionId",
                new { QuestionId = id });

            // Auto-send to moderation if rating drops below threshold (-15)
            if (totalRating <= -15)
            {
                await conn.ExecuteAsync(
                    "UPDATE questions SET status = 'review'::review_status WHERE id = @QuestionId",
                    new { QuestionId = id });
            }

            return Results.Ok(new { questionId = id, rating = totalRating });
        })
        .RequireAuthorization()
        .WithTags("Questions");

        app.MapDelete("/api/questions/{id:guid}", async (Guid id, IDbConnectionService db) =>
        {
            using var conn = await db.CreateConnectionAsync();
            var affected = await conn.ExecuteAsync("DELETE FROM questions WHERE id = @Id", new { Id = id });
            return affected == 0 ? Results.NotFound() : Results.NoContent();
        })
        .RequireAuthorization(policy => policy.RequireRole("admin"))
        .WithTags("Questions");

        app.MapPost("/api/questions/import", async (ImportQuestionsRequest req, IDbConnectionService db) =>
        {
            if (req.Items == null || req.Items.Count == 0)
                return Results.BadRequest(new { message = "Список вопросов пуст." });

            using var conn = await db.CreateConnectionAsync();
            using var tx = conn.BeginTransaction();
            int inserted = 0;
            try
            {
                const string sql = @"
                    INSERT INTO questions (category_id, difficulty, body, main_answer, status)
                    VALUES (@CategoryId, @Difficulty, @Text, @Answer, 'approved')";
                foreach (var item in req.Items)
                {
                    if (item.CategoryId == Guid.Empty || string.IsNullOrWhiteSpace(item.Text) || string.IsNullOrWhiteSpace(item.Answer))
                        continue;

                    await conn.ExecuteAsync(sql, new
                    {
                        item.CategoryId,
                        Difficulty = Math.Clamp(item.Difficulty, 1, 10),
                        Text = item.Text.Trim(),
                        Answer = item.Answer.Trim()
                    }, tx);
                    inserted++;
                }
                tx.Commit();
            }
            catch
            {
                tx.Rollback();
                throw;
            }

            return Results.Ok(new { imported = inserted });
        })
        .RequireAuthorization(policy => policy.RequireRole("admin"))
        .WithTags("Questions");
    }
}
