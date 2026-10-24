using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Abstractions.Repositories;
using Quizalu.Server.Domain;

namespace Quizalu.Server.Features.Categories;

public class DeleteCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
             app.MapDelete("/api/categories/{id}", async (string id, ICategoryRepository repo, CancellationToken ct) =>
        {
            if (!Guid.TryParse(id, out var parsedId))
            {
                return Results.BadRequest(Error.Validation("Id.Invalid", "Category ID is not a valid GUID."));
            }

            if (string.IsNullOrWhiteSpace(id))
            {
                return Results.BadRequest(Error.Validation("Id.Empty", "Category ID cannot be empty."));
            }

            var result = await repo.DeleteAsync(id, ct);
            return result.Match(_ => Results.NoContent(), err => Results.NotFound(err));
        });
    }
}