using ErrorOr;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Extensions;

namespace Quizalu.Server.Features.Categories;

using Dapper;

public class GetAllCategories : IEndpoint
{
    public record Response(Guid Id, string Name);

    const string sql = @"SELECT id, name FROM categories";

    public async Task<ErrorOr<IEnumerable<Response>>> Handle(
        IDbConnectionService connectionService, 
        CancellationToken ct)
    {
        var conn = await connectionService.CreateConnectionAsync();
        
        var categories = await conn.QueryAsync<Response>(sql);

        return categories.ToList();
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/categories", async (
            IDbConnectionService connectionService, 
            CancellationToken ct) =>
        {
            var result = await Handle(connectionService, ct);
            return result.ToResult(Results.Ok);
        });
    }
}
