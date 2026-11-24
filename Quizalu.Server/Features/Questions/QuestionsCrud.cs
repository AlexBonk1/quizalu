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
    }

    public record SaveQuestionRequest(Guid CategoryId, string Text, string Answer, int Difficulty = 3);
    public record ImportQuestionsRequest(List<SaveQuestionRequest> Items);

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/questions", async (Guid? categoryId, IDbConnectionService db) =>
        {
            using var conn = await db.CreateConnectionAsync();
            if (categoryId.HasValue && categoryId.Value != Guid.Empty)
            {
                const string sqlByCat = @"
                    SELECT q.id AS Id, q.category_id AS CategoryId, c.name AS CategoryName,
                           q.body AS Text, q.main_answer AS Answer, q.difficulty AS Difficulty
                    FROM questions q
                    JOIN categories c ON c.id = q.category_id
                    WHERE q.category_id = @CategoryId
                    ORDER BY q.id DESC";
                var rows = (await conn.QueryAsync<QuestionRowDto>(sqlByCat, new { CategoryId = categoryId.Value })).ToList();
                return Results.Ok(rows);
            }

            const string sqlAll = @"
                SELECT q.id AS Id, q.category_id AS CategoryId, c.name AS CategoryName,
                       q.body AS Text, q.main_answer AS Answer, q.difficulty AS Difficulty
                FROM questions q
                JOIN categories c ON c.id = q.category_id
                ORDER BY q.id DESC";
            var allRows = (await conn.QueryAsync<QuestionRowDto>(sqlAll)).ToList();
            return Results.Ok(allRows);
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
                       q.body AS Text, q.main_answer AS Answer, q.difficulty AS Difficulty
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
                       q.body AS Text, q.main_answer AS Answer, q.difficulty AS Difficulty
                FROM questions q
                JOIN categories c ON c.id = q.category_id
                WHERE q.id = @Id";
            var updated = await conn.QuerySingleAsync<QuestionRowDto>(fetchSql, new { Id = id });
            return Results.Ok(updated);
        })
        .RequireAuthorization(policy => policy.RequireRole("admin"))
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
