// using ErrorOr;
// using FluentValidation;
// using Quizalu.Server.Abstractions;
// using Quizalu.Server.Extensions;

// namespace Quizalu.Server.Features.Games;

// using Dapper;
// using Quizalu.Server.Domain;
// using StackExchange.Redis;

// public class GetGameByIdSlice : IEndpoint
// {
//     public record Request(Guid Id);

//     public class Validator : AbstractValidator<Request>
//     {
//         public Validator()
//         {
//             RuleFor(x => x.Id).NotEmpty().WithMessage("Game ID cannot be empty.");
//         }
//     }

// //quizalu:game:id:settings
//     const string sql = @"SELECT id, title FROM games WHERE id = @Id";
//     public record Response(Guid Id, RoomOptions Options, int playerCount, int maxPlayers, GameState State);

//     public static async Task<ErrorOr<Response>> Handle(
//         Request req,
//         IConnectionMultiplexer connectionMultiplexer, 
//         CancellationToken ct)
//     {
//         var redisDb = connectionMultiplexer.GetDatabase();
//         var gameKey = $"game:{req.Id}:state";

//         var gameData = await redisDb.HashGetAllAsync(gameKey);
        
//         var dict = gameData.ToStringDictionary();
//         var game = new Response(
//             req.Id,
//             new RoomOptions
//             {
//                 FiniteQuestions = bool.Parse(dict.GetValueOrDefault("FiniteQuestions", "true")),
//                 MaxPlayers = int.Parse(dict.GetValueOrDefault("MaxPlayers", "10")),
//                 QuestionTimeLimit = int.Parse(dict.GetValueOrDefault("QuestionTimeLimit", "30")),
//                 QuestionChunkSize = int.Parse(dict.GetValueOrDefault("QuestionChunkSize", "1000")),
//                 Category = dict.TryGetValue("Category", out var category) ? new Category(category) : null
//             },
//             playerCount: int.Parse(dict.GetValueOrDefault("PlayerCount", "0")),
//             maxPlayers: int.Parse(dict.GetValueOrDefault("MaxPlayers", "10"))
//         );

//         if (game is null)
//         {
//             // Если в БД не найдено, возвращаем Error.NotFound
//             return Error.NotFound("Game.NotFound", $"Game with ID '{req.Id}' was not found.");
//         }

//         return game;
//     }

//     public void MapEndpoint(IEndpointRouteBuilder app)
//     {
//         app.MapGet("/api/games/{id:guid}", async (
//             Guid id, 
//             HttpContext httpContext,
//             IDbConnectionService connectionService, 
//             CancellationToken ct) =>
//         {
//             var validator = httpContext.RequestServices.GetRequiredService<IValidator<Request>>();
            
//             var req = new Request(id);
//             var result = await Handle(req, validator, connectionService, ct);
//             return result.ToResult();
//         })
//         .WithTags("Games")
//         .AddEndpointFilter<ValidationFilter<Request>>();
//     }
// }
