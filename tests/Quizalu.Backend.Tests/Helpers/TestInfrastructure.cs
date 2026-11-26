using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Net;
using System.Text;
using Dapper;
using Microsoft.Data.Sqlite;
using NSubstitute;
using Quizalu.Server.Abstractions;
using StackExchange.Redis;
using RedisCommandFlags = StackExchange.Redis.CommandFlags;

namespace Quizalu.Backend.Tests.Helpers;

public sealed class SqliteTestDbService : IDbConnectionService, IDisposable
{
    private static bool _initialized;
    private readonly string _connectionString;
    private readonly SqliteConnection _keepAliveConnection;

    static SqliteTestDbService()
    {
        SqlMapper.AddTypeHandler(new GuidTypeHandler());
        SqlMapper.AddTypeHandler(new NullableGuidTypeHandler());
        SqlMapper.AddTypeHandler(new StringArrayTypeHandler());
    }

    public SqliteTestDbService()
    {
        if (!_initialized)
        {
            SQLitePCL.Batteries_V2.Init();
            _initialized = true;
        }

        var dbName = $"quizalu_test_{Guid.NewGuid():N}";
        _connectionString = $"Data Source={dbName};Mode=Memory;Cache=Shared";
        _keepAliveConnection = new SqliteConnection(_connectionString);
        _keepAliveConnection.Open();

        InitializeSchema(_keepAliveConnection);
    }

    public Task<DbConnection> CreateConnectionAsync()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        conn.CreateFunction("GREATEST", (long a, long b) => Math.Max(a, b));
        return Task.FromResult<DbConnection>(conn);
    }

    private static void InitializeSchema(IDbConnection conn)
    {
        conn.Execute("""
            CREATE TABLE users (
                id TEXT PRIMARY KEY COLLATE NOCASE,
                username TEXT NOT NULL UNIQUE,
                email TEXT NOT NULL UNIQUE,
                password_hash TEXT NOT NULL,
                avatar TEXT,
                roles TEXT,
                total_score INTEGER DEFAULT 0
            );

            CREATE TABLE categories (
                id TEXT PRIMARY KEY COLLATE NOCASE,
                name TEXT NOT NULL,
                icon_name TEXT,
                is_active INTEGER DEFAULT 1
            );

            CREATE TABLE questions (
                id TEXT PRIMARY KEY COLLATE NOCASE,
                category_id TEXT COLLATE NOCASE,
                difficulty INTEGER DEFAULT 5,
                body TEXT NOT NULL,
                main_answer TEXT NOT NULL,
                status TEXT DEFAULT 'approved',
                created_at TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE matches (
                id TEXT PRIMARY KEY COLLATE NOCASE,
                played_at TEXT DEFAULT CURRENT_TIMESTAMP,
                players_count INTEGER NOT NULL,
                winner_id TEXT COLLATE NOCASE
            );

            CREATE TABLE match_results (
                match_id TEXT NOT NULL COLLATE NOCASE,
                user_id TEXT NOT NULL COLLATE NOCASE,
                score INTEGER NOT NULL,
                rank INTEGER NOT NULL,
                PRIMARY KEY (match_id, user_id)
            );
            """);
    }

    public void Dispose()
    {
        _keepAliveConnection.Dispose();
    }

    private sealed class GuidTypeHandler : SqlMapper.TypeHandler<Guid>
    {
        public override Guid Parse(object value) =>
            value is Guid g ? g : Guid.Parse(value.ToString()!);

        public override void SetValue(IDbDataParameter parameter, Guid value) =>
            parameter.Value = value.ToString();
    }

    private sealed class NullableGuidTypeHandler : SqlMapper.TypeHandler<Guid?>
    {
        public override Guid? Parse(object value) =>
            value is null or DBNull ? null : Guid.Parse(value.ToString()!);

        public override void SetValue(IDbDataParameter parameter, Guid? value) =>
            parameter.Value = value?.ToString() ?? (object)DBNull.Value;
    }

    private sealed class StringArrayTypeHandler : SqlMapper.TypeHandler<string[]>
    {
        public override string[] Parse(object value) =>
            value is null or DBNull
                ? Array.Empty<string>()
                : value.ToString()!.Split(',', StringSplitOptions.RemoveEmptyEntries);

        public override void SetValue(IDbDataParameter parameter, string[]? value) =>
            parameter.Value = value is null ? string.Empty : string.Join(",", value);
    }
}

public sealed class InMemoryRedisFake
{
    public ConcurrentDictionary<string, ConcurrentDictionary<string, string>> Hashes { get; } = new();
    public ConcurrentDictionary<string, HashSet<string>> Sets { get; } = new();
    public ConcurrentDictionary<string, List<string>> Lists { get; } = new();
    public ConcurrentDictionary<string, ConcurrentDictionary<string, double>> SortedSets { get; } = new();
    public ConcurrentDictionary<string, TimeSpan> Expirations { get; } = new();

    public IConnectionMultiplexer Multiplexer { get; }
    public IDatabase Database { get; }

    public InMemoryRedisFake()
    {
        Database = Substitute.For<IDatabase>();
        Multiplexer = Substitute.For<IConnectionMultiplexer>();
        Multiplexer.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(Database);

        Database.KeyExistsAsync(Arg.Any<RedisKey>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                return Task.FromResult(Hashes.ContainsKey(k) || Sets.ContainsKey(k) || Lists.ContainsKey(k) || SortedSets.ContainsKey(k));
            });

        Database.KeyDeleteAsync(Arg.Any<RedisKey>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                var removed = Hashes.TryRemove(k, out _) | Sets.TryRemove(k, out _) | Lists.TryRemove(k, out _) | SortedSets.TryRemove(k, out _);
                return Task.FromResult(removed);
            });

        Database.KeyExpireAsync(Arg.Any<RedisKey>(), Arg.Any<TimeSpan?>(), Arg.Any<ExpireWhen>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                var ttl = ci.Arg<TimeSpan?>();
                if (ttl.HasValue) Expirations[k] = ttl.Value;
                return Task.FromResult(true);
            });

        Database.HashSetAsync(Arg.Any<RedisKey>(), Arg.Any<HashEntry[]>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                var entries = ci.Arg<HashEntry[]>();
                var dict = Hashes.GetOrAdd(k, _ => new ConcurrentDictionary<string, string>());
                foreach (var e in entries)
                {
                    dict[e.Name.ToString()] = e.Value.ToString();
                }
                return Task.CompletedTask;
            });

        Database.HashGetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                var field = ci.Arg<RedisValue>().ToString();
                if (Hashes.TryGetValue(k, out var dict) && dict.TryGetValue(field, out var val))
                    return Task.FromResult((RedisValue)val);
                return Task.FromResult(RedisValue.Null);
            });

        Database.HashGetAllAsync(Arg.Any<RedisKey>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                if (!Hashes.TryGetValue(k, out var dict))
                    return Task.FromResult(Array.Empty<HashEntry>());
                return Task.FromResult(dict.Select(kv => new HashEntry(kv.Key, kv.Value)).ToArray());
            });

        Database.HashIncrementAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<long>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                var field = ci.Arg<RedisValue>().ToString();
                var delta = ci.Arg<long>();
                var dict = Hashes.GetOrAdd(k, _ => new ConcurrentDictionary<string, string>());
                var current = dict.TryGetValue(field, out var s) && long.TryParse(s, out var parsed) ? parsed : 0;
                var updated = current + delta;
                dict[field] = updated.ToString();
                return Task.FromResult(updated);
            });

        Database.HashDecrementAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<long>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                var field = ci.Arg<RedisValue>().ToString();
                var delta = ci.Arg<long>();
                var dict = Hashes.GetOrAdd(k, _ => new ConcurrentDictionary<string, string>());
                var current = dict.TryGetValue(field, out var s) && long.TryParse(s, out var parsed) ? parsed : 0;
                var updated = current - delta;
                dict[field] = updated.ToString();
                return Task.FromResult(updated);
            });

        Database.SetAddAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                var val = ci.Arg<RedisValue>().ToString();
                var set = Sets.GetOrAdd(k, _ => new HashSet<string>());
                lock (set) return Task.FromResult(set.Add(val));
            });

        Database.SetMembersAsync(Arg.Any<RedisKey>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                if (!Sets.TryGetValue(k, out var set))
                    return Task.FromResult(Array.Empty<RedisValue>());
                lock (set) return Task.FromResult(set.Select(v => (RedisValue)v).ToArray());
            });

        Database.ListRightPushAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<When>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                var val = ci.Arg<RedisValue>().ToString();
                var list = Lists.GetOrAdd(k, _ => new List<string>());
                lock (list)
                {
                    list.Add(val);
                    return Task.FromResult((long)list.Count);
                }
            });

        Database.ListGetByIndexAsync(Arg.Any<RedisKey>(), Arg.Any<long>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                var idx = (int)ci.Arg<long>();
                if (!Lists.TryGetValue(k, out var list))
                    return Task.FromResult(RedisValue.Null);
                lock (list)
                {
                    if (idx < 0 || idx >= list.Count) return Task.FromResult(RedisValue.Null);
                    return Task.FromResult((RedisValue)list[idx]);
                }
            });

        Database.ListLengthAsync(Arg.Any<RedisKey>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                if (!Lists.TryGetValue(k, out var list))
                    return Task.FromResult(0L);
                lock (list) return Task.FromResult((long)list.Count);
            });

        Database.SortedSetAddAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<double>(), Arg.Any<SortedSetWhen>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                var member = ci.Arg<RedisValue>().ToString();
                var score = ci.Arg<double>();
                var zset = SortedSets.GetOrAdd(k, _ => new ConcurrentDictionary<string, double>());
                var added = !zset.ContainsKey(member);
                zset[member] = score;
                return Task.FromResult(added);
            });

        Database.SortedSetIncrementAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<double>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                var member = ci.Arg<RedisValue>().ToString();
                var delta = ci.Arg<double>();
                var zset = SortedSets.GetOrAdd(k, _ => new ConcurrentDictionary<string, double>());
                var updated = zset.AddOrUpdate(member, delta, (_, old) => old + delta);
                return Task.FromResult(updated);
            });

        Database.SortedSetRemoveAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                var member = ci.Arg<RedisValue>().ToString();
                if (!SortedSets.TryGetValue(k, out var zset)) return Task.FromResult(false);
                return Task.FromResult(zset.TryRemove(member, out _));
            });

        Database.SortedSetLengthAsync(Arg.Any<RedisKey>(), Arg.Any<double>(), Arg.Any<double>(), Arg.Any<Exclude>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                if (!SortedSets.TryGetValue(k, out var zset)) return Task.FromResult(0L);
                return Task.FromResult((long)zset.Count);
            });

        Database.SortedSetRankAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<Order>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                var member = ci.Arg<RedisValue>().ToString();
                if (!SortedSets.TryGetValue(k, out var zset) || !zset.ContainsKey(member))
                    return Task.FromResult<long?>(null);
                var ordered = zset.OrderByDescending(x => x.Value).Select(x => x.Key).ToList();
                return Task.FromResult<long?>(ordered.IndexOf(member));
            });

        Database.SortedSetRangeByRankWithScoresAsync(Arg.Any<RedisKey>(), Arg.Any<long>(), Arg.Any<long>(), Arg.Any<Order>(), Arg.Any<RedisCommandFlags>())
            .Returns(ci =>
            {
                var k = ci.Arg<RedisKey>().ToString();
                if (!SortedSets.TryGetValue(k, out var zset))
                    return Task.FromResult(Array.Empty<SortedSetEntry>());
                var order = ci.Arg<Order>();
                var seq = order == Order.Descending
                    ? zset.OrderByDescending(x => x.Value)
                    : zset.OrderBy(x => x.Value);
                return Task.FromResult(seq.Select(x => new SortedSetEntry(x.Key, x.Value)).ToArray());
            });
    }
}

public sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;
    public List<HttpRequestMessage> SentRequests { get; } = new();

    public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        _responder = responder;
    }

    public static HttpResponseMessage JsonResponse(HttpStatusCode status, string json) =>
        new(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        SentRequests.Add(request);
        return await _responder(request, cancellationToken);
    }
}
