using System.Security.Claims;
using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Extensions;

namespace Quizalu.Server.Features.Users;

public class GetMe : IEndpoint
{
    public async Task<ErrorOr<Dictionary<string, string>>> Handle(Dictionary<string, string> tokenClaims, CancellationToken ct)
    {
        if (!tokenClaims.ContainsKey(ClaimTypes.NameIdentifier) && !tokenClaims.ContainsKey("sub"))
        {
            return Error.Unauthorized(code: "Unauthorized", description: "Invalid token claims.");
        }

        return await Task.FromResult<ErrorOr<Dictionary<string, string>>>(tokenClaims);
    }

        public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/users/me", async (HttpContext httpContext, CancellationToken ct) =>
        {
            // Собираем все claims текущего авторизованного пользователя в словарь
            var tokenClaims = httpContext.User.Claims
                .GroupBy(c => c.Type)
                .ToDictionary(g => g.Key, g => g.First().Value);

            var endpoint = new GetMe();
            var result = await endpoint.Handle(tokenClaims, ct);

            return result.ToResult(claims => Results.Ok(claims));
        })
        .RequireAuthorization()
        .WithTags("Auth");
    }
}
