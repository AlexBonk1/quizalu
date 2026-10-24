using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Features.Auth;

public class Login : IEndpoint
{
    public record Request(string Provider, string Token);
    public record Response(string Token);
    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.Provider).NotEmpty().WithMessage("Provider cannot be empty.");
            RuleFor(x => x.Token).NotEmpty().WithMessage("Token cannot be empty.");
        }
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
