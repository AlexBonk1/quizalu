using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Features.Users;


// This endpoint is responsible for banning a user. It accepts a user ID and a reason for the ban, validates the input, and returns an appropriate response.
public class BanUser : IEndpoint
{
    public record Request(Guid UserId, string Reason);

    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.UserId).NotEqual(Guid.Empty).WithMessage("User ID cannot be empty.");
            RuleFor(x => x.Reason).NotEmpty().WithMessage("Ban reason cannot be empty.");
        }
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/users/ban", async (Request req, IValidator<Request> validator) =>
        {
            var validationResult = await validator.ValidateAsync(req);
            if (!validationResult.IsValid)
            {
                var errors = validationResult.Errors.Select(e => Error.Validation(e.PropertyName, e.ErrorMessage)).ToList();
                return Results.BadRequest(errors);
            }

            return Results.NoContent();
        })
        .RequireAuthorization(policy => policy.RequireRole("admin"));
    }
}
