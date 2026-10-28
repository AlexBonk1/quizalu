using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Extensions;
using StackExchange.Redis;

namespace Quizalu.Server.Features.Games;

public class GetGameByIdSlice : IEndpoint
{
    public record Request(Guid Id);

    public class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("Game ID cannot be empty.");
        }
    }

    public record PlayerScoreDto(string UserId, double Score);
    
    public record Response(
        Guid Id, 
        string Title, 
        string CategoryId, 
        int MaxPlayers, 
        int CurrentPlayers, 
        string Status, 
        Guid OwnerId,
        IEnumerable<PlayerScoreDto> Scores
    );

    public async Task<ErrorOr<Response>> Handle(
        Request req,
        IConnectionMultiplexer connection, 
        CancellationToken ct)
    {
        var redisDb = connection.GetDatabase();

        var settingsKey = RedisKeys.LobbySettings(req.Id);
        var hashEntries = await redisDb.HashGetAllAsync(settingsKey);
        
        if (hashEntries.Length == 0)
        {
            return Error.NotFound("Game.NotFound", $"Game with ID '{req.Id}' was not found.");
        }

        var dict = hashEntries.ToDictionary(x => x.Name.ToString(), x => x.Value.ToString(), StringComparer.OrdinalIgnoreCase);

        var title = dict.TryGetValue("title", out var t) ? t : string.Empty;
        var categoryId = dict.TryGetValue("category_id", out var c) ? c : string.Empty;
        var status = dict.TryGetValue("status", out var s) ? s : "Unknown";
        var maxPlayers = int.TryParse(dict.TryGetValue("max_players", out var mp) ? mp : "0", out var mpVal) ? mpVal : 0;
        var currentPlayers = int.TryParse(dict.TryGetValue("current_players", out var cp) ? cp : "0", out var cpVal) ? cpVal : 0;
        var ownerId = Guid.TryParse(dict.TryGetValue("owner_id", out var oi) ? oi : string.Empty, out var ownerParsed) ? ownerParsed : Guid.Empty;

        var scoresKey = RedisKeys.Scores(req.Id);
        var sortedSetEntries = await redisDb.SortedSetRangeByRankWithScoresAsync(scoresKey, 0, -1, Order.Descending);
        
        var scores = sortedSetEntries.Select(x => new PlayerScoreDto(
            UserId: x.Element.ToString(),
            Score: x.Score
        )).ToList();

        var response = new Response(
            Id: req.Id,
            Title: title,
            CategoryId: categoryId,
            MaxPlayers: maxPlayers,
            CurrentPlayers: currentPlayers,
            Status: status,
            OwnerId: ownerId,
            Scores: scores
        );

        return response;
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/games/{id:guid}", async (
            Guid id, 
            IConnectionMultiplexer connection, 
            CancellationToken ct) =>
        {
            var request = new Request(id);
            var slice = new GetGameByIdSlice();
            var result = await slice.Handle(request, connection, ct);
            
            return result.Match(
                response => Results.Ok(response),
                errors => errors.ToProblemDetails()
            );
        })
        .WithTags("Games");
    }
}
