using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Features.Auth;

public class RefreshToken : IEndpoint
{
    public record Request(string RefreshTokenValue);
    public record Response(string Token);

    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.RefreshTokenValue).NotEmpty().WithMessage("Refresh token cannot be empty.");
        }
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/refresh", async (Request req, IValidator<Request> validator) =>
        {
            var validationResult = await validator.ValidateAsync(req);
            if (!validationResult.IsValid)
            {
                var errors = validationResult.Errors.Select(e => Error.Validation(e.PropertyName, e.ErrorMessage)).ToList();
                return Results.BadRequest(errors);
            }
            return Results.Ok(new Response("new-jwt-token-stub"));
        });
    }
}
