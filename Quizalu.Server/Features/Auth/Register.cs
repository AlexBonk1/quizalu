using Dapper;
using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Extensions;

namespace Quizalu.Server.Features.Auth;

public class Register : IEndpoint
{
    public record Request(string Name, string Email, string Password, string AvatarUrl);
    public record Response(string Token);

    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("Name cannot be empty.");
            RuleFor(x => x.Email).NotEmpty().EmailAddress().WithMessage("Valid email is required.");
            RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(100).WithMessage("Password must be at least 8 characters long.");
            RuleFor(x => x.AvatarUrl).NotEmpty().WithMessage("Avatar URL cannot be empty.");
        }
    }

    public async Task<ErrorOr<string>> HandleAsync(Request request, 
                                ITokenService tokenService, 
                                IDbConnectionService dbConnectionService,
                                ILogger<Register> logger,
                                CancellationToken cancellationToken)
    {
        using var connection = await dbConnectionService.CreateConnectionAsync();

        var existingUser = await connection.QuerySingleOrDefaultAsync<User>(
            "SELECT * FROM users WHERE email = @Email", new { request.Email});
        if (existingUser != null)
        {
            return Error.Validation("Email", "A user with this email already exists.");
        }
        var existingUserByName = await connection.QuerySingleOrDefaultAsync<User>(
            "SELECT * FROM users WHERE username = @Name", new { request.Name});
        if (existingUserByName != null)
        {
            return Error.Validation("Name", "A user with this name already exists.");
        }
        var hashedPassword = PasswordHasher.HashPassword(request.Password);
        var roles = new string[] { "player" };
        var transaction = connection.BeginTransaction();
        try
        {
        connection.Execute(
            "INSERT INTO users (username, email, password_hash, avatar,roles) VALUES (@Name, @Email, @hashedPassword, @AvatarUrl,@Roles)",
            new { request.Name, request.Email, hashedPassword, request.AvatarUrl, Roles = roles }, transaction);

        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred while creating a new user.");
            transaction.Rollback();
            return Error.Failure("DatabaseError", "An error occurred while creating the user.");
        }
        transaction.Commit();
        var authCredentials = new ProviderAuthResult
        {
            Email = request.Email,
            Name = request.Name,
            Password = request.Password
        };
        var tokenResult = tokenService.GenerateToken(authCredentials, roles);
        return tokenResult;
    }
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/register", async (Request request, ITokenService tokenService, IDbConnectionService dbConnectionService, ILogger<Register> logger, CancellationToken cancellationToken) =>
        {
            var result = await HandleAsync(request, tokenService, dbConnectionService, logger,cancellationToken);
            return result.ToResult((token) => Results.Ok(new Response(token)));
            
        }).AddEndpointFilter<ValidationFilter<Request>>()
        .WithTags("Auth")
           .AllowAnonymous();
}
}
