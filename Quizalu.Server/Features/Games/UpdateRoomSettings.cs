using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Domain;
using Quizalu.Server.Extensions;
using StackExchange.Redis;
using System.Security.Claims;

namespace Quizalu.Server.Features.Games;

public class UpdateRoomSettingsSlice : IEndpoint
{
    public record Request(Guid GameId, string Title, RoomOptions Options);

    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.GameId).NotEmpty();
            RuleFor(x => x.Title).NotEmpty();
            RuleFor(x => x.Options).NotNull();
            RuleFor(x => x.Options.MaxPlayers).InclusiveBetween(1, 100);
            RuleFor(x => x.Options.QuestionTimeLimit).GreaterThan(0);
            RuleFor(x => x.Options.QuestionChunkSize).GreaterThan(0);
        }
    }

    public async Task<ErrorOr<Success>> Handle(
        Request req,
        IConnectionMultiplexer connectionMultiplexer,
        Guid userId,
        CancellationToken ct)
    {
        var redisDb = connectionMultiplexer.GetDatabase();
        var settingsKey = RedisKeys.LobbySettings(req.GameId);

        var lobbyExists = await redisDb.KeyExistsAsync(settingsKey);
        if (!lobbyExists)
        {
            return Error.NotFound("Game.NotFound", "Game room not found.");
        }

        var ownerIdStr = await redisDb.HashGetAsync(settingsKey, "owner_id");
        if (!ownerIdStr.HasValue || !Guid.TryParse(ownerIdStr.ToString(), out var ownerId) || ownerId != userId)
        {
            return Error.Forbidden("Game.Forbidden", "Only the owner can update room settings.");
        }

        var status = await redisDb.HashGetAsync(settingsKey, "status");
        if (status.HasValue && !string.Equals(status.ToString(), "Lobby", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Validation("Game.InvalidState", "Cannot update settings once the game has started.");
        }

        var hashEntries = new[]
        {
            new HashEntry("title", req.Title),
            new HashEntry("category_id", req.Options.CategoryId?.ToString() ?? string.Empty),
            new HashEntry("max_players", req.Options.MaxPlayers),
            new HashEntry("question_time_limit", req.Options.QuestionTimeLimit),
            new HashEntry("question_chunk_size", req.Options.QuestionChunkSize),
            new HashEntry("is_finite", req.Options.FiniteQuestions ? "true" : "false"),
            new HashEntry("difficulty", req.Options.Difficulty)
        };

        await redisDb.HashSetAsync(settingsKey, hashEntries);

        return Result.Success;
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("/api/games/{id:guid}/settings", async (
            Guid id,
            Request body,
            IConnectionMultiplexer connectionMultiplexer,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var userIdStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value;
            if (string.IsNullOrEmpty(userIdStr) || !Guid.TryParse(userIdStr, out var userId))
            {
                return Results.Unauthorized();
            }

            var request = new Request(id, body.Title, body.Options);
            var validator = new Validator();
            var validationResult = await validator.ValidateAsync(request, ct);
            if (!validationResult.IsValid)
            {
                return Results.ValidationProblem(validationResult.ToDictionary());
            }

            var slice = new UpdateRoomSettingsSlice();
            var result = await slice.Handle(request, connectionMultiplexer, userId, ct);

            return result.Match(
                _ => Results.Ok(new { message = "Settings updated successfully" }),
                errors => errors.ToProblemDetails()
            );
        })
        .RequireAuthorization()
        .WithTags("Games");
    }
}
