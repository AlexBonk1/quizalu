using Dapper;
using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Features.Auth;

public class Login : IEndpoint
{
    public record Request(string Provider, string Username, string Password);
    public record Response(string Token);
    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.Provider).NotEmpty().WithMessage("Provider cannot be empty.");
            RuleFor(x => x.Username).NotEmpty().WithMessage("Username cannot be empty.");
            RuleFor(x => x.Password).NotEmpty().WithMessage("Password cannot be empty.");
        }
    }

    public async Task<ErrorOr<string>> HandleAsync(Request request, IAuthProvider authProvider,
                                 ITokenService tokenService,
                                 IDbConnectionService dbConnectionService,
                                 ILogger<Login> logger,
                                 CancellationToken cancellationToken)
    {
        var authResult = await authProvider.AuthenticateAsync(request.Username, cancellationToken);
        if (authResult.IsError)
        {
            return authResult.Errors;
        }
        var dbConnection = await dbConnectionService.CreateConnectionAsync();
        var user = await dbConnection.QuerySingleOrDefaultAsync<User>(
            "SELECT * FROM users WHERE external_user_id = @ExternalUserId AND provider = @Provider",
            new { ExternalUserId = authResult.Value.ExternalUserId, Provider = request.Provider });
        

        var token = tokenService.GenerateToken(authResult.Value,roles: new string[] { "player" });
        return token;
    }
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", async (Request req, IValidator<Request> validator) =>
        {
            var validationResult = await validator.ValidateAsync(req);
            if (!validationResult.IsValid)
            {
                var errors = validationResult.Errors.Select(e => Error.Validation(e.PropertyName, e.ErrorMessage)).ToList();
                return Results.BadRequest(errors);
            }
            return Results.Ok(new Response("jwt-token-stub"));
        });
    }
}
