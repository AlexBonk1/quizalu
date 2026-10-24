using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Abstractions.Repositories;
using Quizalu.Server.Domain;

namespace Quizalu.Server.Features.Categories;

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

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/categories", async (Request req, ICategoryRepository repo,
                                                 IValidator<Request> validator, CancellationToken ct) =>
        {
            var validationResult = await validator.ValidateAsync(req, ct);
            if (!validationResult.IsValid)
            {
                var errors = validationResult.Errors.Select(e => Error.Validation(e.PropertyName, e.ErrorMessage)).ToList();
                return Results.BadRequest(errors);
            }

            var category = new Category(req.Name);
            var result = await repo.AddAsync(category, ct);
            return result.Match(c => Results.Created($"/api/categories/{c.Name}", c), err => Results.BadRequest(err));
        });
    }
}
