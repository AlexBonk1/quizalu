using ErrorOr;
using FluentValidation;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Extensions;

namespace Quizalu.Server.Features.Categories;

using Dapper;

public class DeleteCategory : IEndpoint
{
    public record Request(Guid Id);

    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.Id)
                .NotEmpty().WithMessage("Category ID cannot be empty.");
        }
    }

    const string sqlSelect = @"SELECT id FROM categories WHERE id = @Id";
    const string sqlDelete = @"DELETE FROM categories WHERE id = @Id";

    public async Task<ErrorOr<Deleted>> Handle(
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

        var existingId = await conn.QueryFirstOrDefaultAsync<Guid?>(sqlSelect, new { req.Id });
        if (existingId is null)
        {
            return Error.NotFound("Category.NotFound", $"Category with ID '{req.Id}' was not found.");
        }

        await conn.ExecuteAsync(sqlDelete, new { req.Id });

        return Result.Deleted;
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("/api/categories/{id:guid}", async (
            Guid id, 
            IValidator<Request> validator,
            IDbConnectionService connectionService, 
            CancellationToken ct) =>
        {
            var req = new Request(id);
            var result = await Handle(req, validator, connectionService, ct);
            
            return result.ToResult();
        });
    }
}