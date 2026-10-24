using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Features.Users;

public class UploadAvatar : IEndpoint
{
    public class Validator : AbstractValidator<IFormFile?>
    {
        public Validator()
        {
            RuleFor(x => x).NotNull().WithMessage("Avatar file is required.");
        }
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/users/me/avatar", async (IFormFile? file, IValidator<IFormFile?> validator) =>
        {
            var validationResult = await validator.ValidateAsync(file);
            if (!validationResult.IsValid)
            {
                var errors = validationResult.Errors.Select(e => Error.Validation(e.PropertyName, e.ErrorMessage)).ToList();
                return Results.BadRequest(errors);
            }

            return Results.Ok(new { Url = "/avatars/uploaded.png" });
        });
    }
}
