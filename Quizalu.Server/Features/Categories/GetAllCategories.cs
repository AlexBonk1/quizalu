using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Abstractions.Repositories;

namespace Quizalu.Server.Features.Categories;

public class GetAllCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/categories", async (ICategoryRepository repo, CancellationToken ct) =>
        {
            var result = await repo.GetAllAsync(ct);
            return result.Match(Results.Ok, err => Results.BadRequest(err));
        });
    }
}
