using Dapper;
using Quizalu.Server.Abstractions;
using StackExchange.Redis;

namespace Quizalu.Server.Services;

public static class MatchStatsSyncService
{
    public static async Task SyncGameAsync(Guid gameId, IConnectionMultiplexer redis, IDbConnectionService db)
    {
        var redisDb = redis.GetDatabase();
        var settingsKey = RedisKeys.LobbySettings(gameId);
        if (!await redisDb.KeyExistsAsync(settingsKey)) return;

        var scoresKey = RedisKeys.Scores(gameId);
        var entries = await redisDb.SortedSetRangeByRankWithScoresAsync(scoresKey, 0, -1, Order.Descending);

        var players = entries
            .Select(x => (UserId: Guid.TryParse(x.Element.ToString(), out var uid) ? uid : Guid.Empty, Score: Math.Max(0, (int)x.Score)))
            .Where(p => p.UserId != Guid.Empty)
            .ToList();

        if (players.Count == 0 || players.All(p => p.Score == 0))
            return;

        // Reuse the room's current match_id so repeated syncs update instead of duplicating
        var matchIdVal = await redisDb.HashGetAsync(settingsKey, "match_id");
        Guid matchId;
        if (!matchIdVal.HasValue || !Guid.TryParse(matchIdVal.ToString(), out matchId) || matchId == Guid.Empty)
        {
            matchId = Guid.NewGuid();
            await redisDb.HashSetAsync(settingsKey, [new HashEntry("match_id", matchId.ToString())]);
        }

        Guid? winnerId = players.FirstOrDefault().UserId;
        if (winnerId == Guid.Empty) winnerId = null;

        using var conn = await db.CreateConnectionAsync();
        using var tx = conn.BeginTransaction();
        try
        {
            const string upsertMatchSql = @"
                INSERT INTO matches (id, played_at, players_count, winner_id)
                VALUES (@Id, CURRENT_TIMESTAMP, @PlayersCount, @WinnerId)
                ON CONFLICT (id) DO UPDATE SET
                    players_count = GREATEST(matches.players_count, EXCLUDED.players_count),
                    winner_id = EXCLUDED.winner_id";
            await conn.ExecuteAsync(upsertMatchSql, new
            {
                Id = matchId,
                PlayersCount = Math.Max(1, players.Count),
                WinnerId = winnerId
            }, tx);

            const string upsertResultSql = @"
                INSERT INTO match_results (match_id, user_id, score, rank)
                VALUES (@MatchId, @UserId, @Score, @Rank)
                ON CONFLICT (match_id, user_id) DO UPDATE SET
                    score = GREATEST(match_results.score, EXCLUDED.score),
                    rank = EXCLUDED.rank";

            int rank = 1;
            foreach (var p in players)
            {
                await conn.ExecuteAsync(upsertResultSql, new
                {
                    MatchId = matchId,
                    UserId = p.UserId,
                    Score = p.Score,
                    Rank = rank++
                }, tx);
            }

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public static async Task SyncAllActiveGamesAsync(IConnectionMultiplexer redis, IDbConnectionService db)
    {
        var redisDb = redis.GetDatabase();
        var lobbyIds = await redisDb.SetMembersAsync(RedisKeys.Lobbies);
        foreach (var val in lobbyIds)
        {
            if (Guid.TryParse(val.ToString(), out var gameId))
            {
                try
                {
                    await SyncGameAsync(gameId, redis, db);
                }
                catch
                {
                    // Do not fail leaderboard fetch if one lobby has transient state
                }
            }
        }
    }
}
