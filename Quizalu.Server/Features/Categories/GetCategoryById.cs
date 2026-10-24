using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Abstractions.Repositories;

namespace Quizalu.Server.Features.Categories;

public class GetCategoryById : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/categories/{id}", async (string id, ICategoryRepository repo, CancellationToken ct) =>
        {
            var result = await repo.GetByIdAsync(id, ct);
            return result.Match(Results.Ok, err => Results.NotFound(err));
        });
    }
}
