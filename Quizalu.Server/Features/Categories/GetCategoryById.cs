using ErrorOr;
using FluentValidation;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Extensions;

namespace Quizalu.Server.Features.Categories;

using Dapper;

public class GetCategoryById : IEndpoint
{
    public record Request(Guid Id);

    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("Category ID cannot be empty.");
        }
    }

    public record Response(Guid Id, string Name);

    const string sql = @"SELECT id, name FROM categories WHERE id = @Id";

    public async Task<ErrorOr<Response>> Handle(
        Request req, 
        IValidator<Request> validator, 
        IDbConnectionService connectionService, 
        CancellationToken ct)
    {
        var validationResult = await validator.ValidateAsync(req, ct);
        if (!validationResult.IsValid)
        {
            return validationResult.ToErrorOr();
        }

        var conn = await connectionService.CreateConnectionAsync();
        var category = await conn.QueryFirstOrDefaultAsync<Response>(sql, new { req.Id });

        if (category is null)
        {
            return Error.NotFound("Category.NotFound", $"Category with ID '{req.Id}' was not found.");
        }

        return category;
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/categories/{id:guid}", async (
            Guid id, 
            IValidator<Request> validator, 
            IDbConnectionService connectionService, 
            CancellationToken ct) =>
        {
            var req = new Request(id);
            var result = await Handle(req, validator, connectionService, ct);
            return result.ToResult(Results.Ok);
        });
    }
}
