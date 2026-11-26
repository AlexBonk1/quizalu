using Dapper;
using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Extensions;

namespace Quizalu.Server.Features.Auth;

public class Login : IEndpoint
{
    public record Request(string Provider, string? Username, string? Email, string Password);
    public record Response(string Token);
    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.Provider).NotEmpty().WithMessage("Provider cannot be empty.");
            RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(100).WithMessage("Password must be at least 8 characters long.");
        }
    }

    public record Userdto
    {
        public Guid Id { get; init; }
        public string[]? Roles { get; init; }
    }
    public async Task<ErrorOr<string>> HandleAsync(Request request,IEnumerable<IAuthProvider> authProviders,
                                 ITokenService tokenService,
                                 IDbConnectionService dbConnectionService,
                                 ILogger<Login> logger,
                                 CancellationToken cancellationToken)
    {
        var authProvider = authProviders.FirstOrDefault(p => p.ProviderName == request.Provider);
        if (authProvider == null)
        {
            return Error.Validation("Provider", "Invalid provider.");
        }
        //case
        var credentials = System.Text.Json.JsonSerializer.Serialize(new { Email = request.Email, Name = request.Username, Password = request.Password });
        var authResult = await authProvider.AuthenticateAsync(credentials, cancellationToken);



        if (authResult.IsError)
        {
            return authResult.Errors;
        }
        var dbConnection = await dbConnectionService.CreateConnectionAsync();
        var user = await dbConnection.QuerySingleOrDefaultAsync<Userdto>(
            "SELECT id AS Id ,roles AS Roles FROM users WHERE Id = @Id",
                        new{ Id = authResult.Value.ExternalUserId });

        if (user == null)
        {
            return Error.NotFound("User", "User not found.");
        }

        var token = tokenService.GenerateToken(authResult.Value, roles: user.Roles ?? Array.Empty<string>());
        return token;
    }
        public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", async (Request request,IEnumerable<IAuthProvider> authProviders,
                                 ITokenService tokenService,
                                 IDbConnectionService dbConnectionService,
                                 ILogger<Login> logger,
                                 CancellationToken cancellationToken) =>
        {
            var result = await HandleAsync(request, authProviders, tokenService, dbConnectionService, logger, cancellationToken);

            return result.ToResult((token) => Results.Ok(new Response(token)));
        })
        .WithTags("Auth")
        .AddEndpointFilter<ValidationFilter<Request>>();
    }
}
