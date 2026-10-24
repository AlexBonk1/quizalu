using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Abstractions.Repositories;

namespace Quizalu.Server.Features.Users;

public class UpdateUserStats : IEndpoint
{
    public record Request(bool Won, int ScoreDelta);

    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.ScoreDelta).NotNull();
        }
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/users/{id:guid}", async (Guid id, Request req, IUserRepository repo, IValidator<Request> validator, CancellationToken ct) =>
        {
            if (id == Guid.Empty)
            {
                return Results.BadRequest(Error.Validation("Id.Empty", "User ID cannot be empty."));
            }

            var validationResult = await validator.ValidateAsync(req, ct);
            if (!validationResult.IsValid)
            {
                var errors = validationResult.Errors.Select(e => Error.Validation(e.PropertyName, e.ErrorMessage)).ToList();
                return Results.BadRequest(errors);
            }

            var result = await repo.UpdateStatsAsync(id, req.Won, req.ScoreDelta, ct);
            return result.Match(_ => Results.NoContent(), err => Results.BadRequest(err));
        });
    }
}
