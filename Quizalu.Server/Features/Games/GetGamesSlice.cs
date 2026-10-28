using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Quizalu.Server.Abstractions;
using StackExchange.Redis;

namespace Quizalu.Server.Features.Games;

public class GetGamesSlice : IEndpoint
{
        public record Request(int Page = 1, int PageSize = 10, string? Filter = null, bool? IsOpen = null);

        public record GamesDto(Guid Id, string Title, string CategoryId, int MaxPlayers, int CurrentPlayers, string Status, Guid OwnerId);
                public async Task<ErrorOr<IEnumerable<GamesDto>>> Handle(Request req,
                            IConnectionMultiplexer connection, CancellationToken ct)
        {
            var redisDb = connection.GetDatabase();
            var games = new List<GamesDto>();

            // Получаем список всех ID активных лобби из Set по ключу RedisKeys.Lobbies
            var lobbyIds = await redisDb.SetMembersAsync(RedisKeys.Lobbies);
            if (lobbyIds.Length == 0) return games;

            foreach (var lobbyIdVal in lobbyIds)
            {
                if (!Guid.TryParse(lobbyIdVal.ToString(), out var gameId)) continue;

                // Получаем настройки лобби по ключу RedisKeys.LobbySettings(gameId)
                var settingsKey = RedisKeys.LobbySettings(gameId);
                var hashEntries = await redisDb.HashGetAllAsync(settingsKey);
                if (hashEntries.Length == 0) continue;

                var dict = hashEntries.ToDictionary(x => x.Name.ToString(), x => x.Value.ToString(), StringComparer.OrdinalIgnoreCase);

                var title = dict.TryGetValue("title", out var t) ? t : string.Empty;
                var categoryId = dict.TryGetValue("category_id", out var c) ? c : string.Empty;
                var status = dict.TryGetValue("status", out var s) ? s : "Unknown";

                // Применяем текстовый фильтр по Title или CategoryId, если задан
                if (!string.IsNullOrWhiteSpace(req.Filter) &&
                    !title.Contains(req.Filter, StringComparison.OrdinalIgnoreCase) &&
                    !categoryId.Contains(req.Filter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (req.IsOpen.HasValue)
                {
                    bool isOpenStatus = status.Equals("Lobby", StringComparison.OrdinalIgnoreCase);
                    if (req.IsOpen.Value != isOpenStatus)
                    {
                        continue;
                    }
                }

                games.Add(new GamesDto(
                    Id: gameId,
                    Title: title,
                    CategoryId: categoryId,
                    MaxPlayers: int.TryParse(dict.TryGetValue("max_players", out var mp) ? mp : "0", out var mpVal) ? mpVal : 0,
                    CurrentPlayers: int.TryParse(dict.TryGetValue("current_players", out var cp) ? cp : "0", out var cpVal) ? cpVal : 0,
                    Status: status,
                    OwnerId: Guid.TryParse(dict.TryGetValue("owner_id", out var oi) ? oi : string.Empty, out var ownerParsed) ? ownerParsed : Guid.Empty
                ));
            }

            var pagedGames = games
                .Skip((req.Page - 1) * req.PageSize)
                .Take(req.PageSize)
                .ToList();

            return pagedGames;
        }
        public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/games", async (int page, int pageSize, string? filter, IConnectionMultiplexer connection, CancellationToken ct) =>
        {
            var request = new Request(page, pageSize, filter, null);
            var slice = new GetGamesSlice();
            var result = await slice.Handle(request, connection, ct);
            
            return result.Match(
                games => Results.Ok(games),
                errors => Results.BadRequest(errors)
            );
        });
    }
}
