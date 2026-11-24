using ErrorOr;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Domain;

namespace Quizalu.Server.Features.Categories;

using Dapper;
using Quizalu.Server.Extensions;
public class CreateCategory : IEndpoint
{
    public record Request(string Name);

    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("Category name cannot be empty.");
        }
    }

    const string sql = @"INSERT INTO categories (name) VALUES (@Name) RETURNING id";
    public async Task<ErrorOr<Created>> Handle(Request req, IValidator<Request> validator, 
         IDbConnectionService connection, CancellationToken ct)
    {
            var conn = await connection.CreateConnectionAsync();
        
            var category = new Category(req.Name);
            var result = await conn.ExecuteAsync(sql, new { Name = category.Name });

            return Result.Created;
    }
        public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/categories", async (Request req, IValidator<Request> validator,
         IDbConnectionService connection, CancellationToken ct) => 
        {  
            var result = await Handle(req, validator, connection, ct);
            return result.ToResult();
        })
        .AddEndpointFilter<ValidationFilter<Request>>()
        .RequireAuthorization(policy => policy.RequireRole("admin"));
    }
}
