using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Abstractions.Repositories;
using Quizalu.Server.Domain;

namespace Quizalu.Server.Features.Auth;

public class Register : IEndpoint
{
    public record Request(string Name, string Email, string Password, string AvatarUrl);
    public record Response(Guid Id, string Name, string Email);

    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("Name cannot be empty.");
            RuleFor(x => x.Email).NotEmpty().EmailAddress().WithMessage("Valid email is required.");
            RuleFor(x => x.Password).NotEmpty().WithMessage("Password cannot be empty.");
        }
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/register", async (Request req, IUserRepository repo, IValidator<Request> validator, CancellationToken ct) =>
        {
            var validationResult = await validator.ValidateAsync(req, ct);
            if (!validationResult.IsValid)
            {
                var errors = validationResult.Errors.Select(e => Error.Validation(e.PropertyName, e.ErrorMessage)).ToList();
                return Results.BadRequest(errors);
            }

            var user = new User(req.Name, req.Email, req.Password, req.AvatarUrl);
            var result = await repo.CreateAsync(user, ct);

            return result.Match(
                u => Results.Created($"/api/users/{u.Id}", new Response(u.Id, u.Name, u.Email)),
                err => Results.BadRequest(err)
            );
        });
    }
}
