// using ErrorOr;
// using FluentValidation;
// using Microsoft.AspNetCore.Builder;
// using Microsoft.AspNetCore.Http;
// using Microsoft.AspNetCore.Routing;
// using Quizalu.Server.Abstractions;

// namespace Quizalu.Server.Features.Users;


// When game ends, this endpoint is called to update the user's statistics. It accepts a user ID, a boolean indicating whether the user won, and an integer representing the score delta. The input is validated, and the user's statistics are updated accordingly.
// public class UpdateUserStats : IEndpoint
// {
//     public record Request(bool Won, int ScoreDelta);

//     public class Validator : AbstractValidator<Request>
//     {
//         public Validator()
//         {
//             RuleFor(x => x.ScoreDelta).NotNull();
//         }
//     }

//     public void MapEndpoint(IEndpointRouteBuilder app)
//     {
//         // throw new NotImplementedException("This endpoint is not yet implemented. Please implement the user stats update logic.");
//         app.MapPost("/api/users/{id:guid}", async (Guid id, Request req, IValidator<Request> validator, CancellationToken ct) =>
//         {
//             return new User();
//             if (id == Guid.Empty)
//             {
//                 return Results.BadRequest(Error.Validation("Id.Empty", "User ID cannot be empty."));
//             }

//             var validationResult = await validator.ValidateAsync(req, ct);
//             if (!validationResult.IsValid)
//             {
//                 var errors = validationResult.Errors.Select(e => Error.Validation(e.PropertyName, e.ErrorMessage)).ToList();
//                 return Results.BadRequest(errors);
//             }

//             var result = await repo.UpdateStatsAsync(id, req.Won, req.ScoreDelta, ct);
//             return result.Match(_ => Results.NoContent(), err => Results.BadRequest(err));
//         });
//     }
// }
