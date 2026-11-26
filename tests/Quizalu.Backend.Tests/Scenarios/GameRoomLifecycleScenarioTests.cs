using Dapper;
using ErrorOr;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Quizalu.Backend.Tests.Helpers;
using Quizalu.Server;
using Quizalu.Server.Domain;
using Quizalu.Server.Features.Gameplay;
using Quizalu.Server.Features.Games;
using StackExchange.Redis;

namespace Quizalu.Backend.Tests.Scenarios;

public class GameRoomLifecycleScenarioTests : IDisposable
{
    private readonly SqliteTestDbService _db = new();

    private static IHubContext<GameHub> CreateHubContextMock()
    {
        var hub = Substitute.For<IHubContext<GameHub>>();
        var clients = Substitute.For<IHubClients>();
        var proxy = Substitute.For<IClientProxy>();
        clients.Group(Arg.Any<string>()).Returns(proxy);
        hub.Clients.Returns(clients);
        return hub;
    }

    private async Task SeedQuestionsAsync(Guid categoryId, int count, int difficulty = 2)
    {
        using var conn = await _db.CreateConnectionAsync();
        for (int i = 1; i <= count; i++)
        {
            await conn.ExecuteAsync(
                "INSERT INTO questions (id, category_id, difficulty, body, main_answer, status) VALUES (@Id, @Cat, @Diff, @Body, @Ans, 'approved')",
                new
                {
                    Id = Guid.NewGuid().ToString(),
                    Cat = categoryId.ToString(),
                    Diff = difficulty,
                    Body = $"Вопрос номер {i}",
                    Ans = $"Ответ {i}"
                });
        }
    }

    [Fact]
    public async Task FiniteGameScenario_LobbyToInProgressToFinished_SyncsScoresToDatabase()
    {
        // Arrange
        var redis = new InMemoryRedisFake();
        var hub = CreateHubContextMock();
        var ownerId = Guid.NewGuid();
        var player2Id = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        await SeedQuestionsAsync(categoryId, count: 2, difficulty: 2);

        var createSlice = new CreateGameSlice();
        var updateSlice = new UpdateRoomSettingsSlice();
        var joinHandler = new JoinGame.Handler(_db, redis.Multiplexer, hub);
        var startHandler = new StartGame.Handler(_db, redis.Multiplexer, hub);
        var submitHandler = new SubmitAnswer.Handler(_db, redis.Multiplexer, hub, Substitute.For<ILogger<SubmitAnswer.Handler>>());

        // Act 1: Create room (Lobby)
        var created = await createSlice.Handle(
            new CreateGameSlice.Request("Турнир", new RoomOptions { MaxPlayers = 4, QuestionChunkSize = 2, QuestionTimeLimit = 30, CategoryId = categoryId, Difficulty = 1, FiniteQuestions = true }),
            redis.Multiplexer,
            ownerId,
            CancellationToken.None);
        Assert.False(created.IsError);
        var gameId = created.Value.GameId;

        // Act 2: Update settings while still in Lobby
        var updated = await updateSlice.Handle(
            new UpdateRoomSettingsSlice.Request(gameId, "Турнир Обновлённый", new RoomOptions { MaxPlayers = 4, QuestionChunkSize = 2, QuestionTimeLimit = 45, CategoryId = categoryId, Difficulty = 1, FiniteQuestions = true }),
            redis.Multiplexer,
            ownerId,
            CancellationToken.None);
        Assert.False(updated.IsError);

        // Act 3: Second player joins Lobby
        var joinRes = await joinHandler.HandleAsync(new JoinGame.Request(gameId), player2Id, CancellationToken.None);
        Assert.False(joinRes.IsError);
        Assert.Null(joinRes.Value);

        // Act 4: Owner starts game (Lobby -> InProgress)
        var startRes = await startHandler.HandleAsync(new StartGame.Request(gameId), ownerId, CancellationToken.None);
        Assert.False(startRes.IsError);
        Assert.Equal("InProgress", (await redis.Database.HashGetAsync(RedisKeys.LobbySettings(gameId), "status")).ToString());

        // Negative check: settings cannot be updated once InProgress
        var updateInProgress = await updateSlice.Handle(
            new UpdateRoomSettingsSlice.Request(gameId, "Поздно", new RoomOptions { MaxPlayers = 4, QuestionChunkSize = 2, QuestionTimeLimit = 45 }),
            redis.Multiplexer,
            ownerId,
            CancellationToken.None);
        Assert.True(updateInProgress.IsError);
        Assert.Equal(ErrorType.Validation, updateInProgress.FirstError.Type);

        // Act 5: Player 2 submits wrong answer, then correct answer for Q1, then Q2
        var firstQuestion = startRes.Value;
        var wrongAns = await submitHandler.HandleAsync(new SubmitAnswer.Request(gameId, "совсем неверно"), player2Id, CancellationToken.None);
        Assert.False(wrongAns.IsError);

        var rightQ1 = await submitHandler.HandleAsync(new SubmitAnswer.Request(gameId, firstQuestion.Answer), player2Id, CancellationToken.None);
        Assert.False(rightQ1.IsError);

        var secondQId = Guid.Parse((await redis.Database.HashGetAsync(RedisKeys.LobbySettings(gameId), "question_id")).ToString());
        using var conn = await _db.CreateConnectionAsync();
        var secondAnswer = await conn.ExecuteScalarAsync<string>("SELECT main_answer FROM questions WHERE id = @Id", new { Id = secondQId.ToString() });

        var rightQ2 = await submitHandler.HandleAsync(new SubmitAnswer.Request(gameId, secondAnswer!), player2Id, CancellationToken.None);
        Assert.False(rightQ2.IsError);

        // Assert: Finite game transitions to Finished and syncs results to DB
        var finalStatus = (await redis.Database.HashGetAsync(RedisKeys.LobbySettings(gameId), "status")).ToString();
        var savedScore = await conn.ExecuteScalarAsync<int>("SELECT score FROM match_results WHERE user_id = @Uid", new { Uid = player2Id.ToString() });

        Assert.Equal("Finished", finalStatus);
        Assert.Equal(12, savedScore);
    }

    [Fact]
    public async Task EndlessGameScenario_ReloadsNextChunkAndEndsManually()
    {
        // Arrange
        var redis = new InMemoryRedisFake();
        var hub = CreateHubContextMock();
        var ownerId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        await SeedQuestionsAsync(categoryId, count: 3, difficulty: 5);

        var createSlice = new CreateGameSlice();
        var startHandler = new StartGame.Handler(_db, redis.Multiplexer, hub);
        var submitHandler = new SubmitAnswer.Handler(_db, redis.Multiplexer, hub, Substitute.For<ILogger<SubmitAnswer.Handler>>());
        var endHandler = new EndGame.Handler(_db, redis.Multiplexer, hub);

        var created = await createSlice.Handle(
            new CreateGameSlice.Request("Бесконечная", new RoomOptions { MaxPlayers = 4, QuestionChunkSize = 1, QuestionTimeLimit = 30, CategoryId = categoryId, Difficulty = 2, FiniteQuestions = false }),
            redis.Multiplexer,
            ownerId,
            CancellationToken.None);
        var gameId = created.Value.GameId;

        var startRes = await startHandler.HandleAsync(new StartGame.Request(gameId), ownerId, CancellationToken.None);
        Assert.False(startRes.IsError);

        // Act 1: Answer the single question in chunk 1 -> endless mode stays InProgress and reloads a chunk
        await submitHandler.HandleAsync(new SubmitAnswer.Request(gameId, startRes.Value.Answer), ownerId, CancellationToken.None);
        var statusAfterChunk = (await redis.Database.HashGetAsync(RedisKeys.LobbySettings(gameId), "status")).ToString();

        // Act 2: Owner forces EndGame -> Finished
        var endRes = await endHandler.HandleAsync(new EndGame.Request(gameId), ownerId, CancellationToken.None);
        var statusAfterEnd = (await redis.Database.HashGetAsync(RedisKeys.LobbySettings(gameId), "status")).ToString();

        // Assert
        Assert.Equal("InProgress", statusAfterChunk);
        Assert.False(endRes.IsError);
        Assert.Equal("Finished", statusAfterEnd);
    }

    [Fact]
    public async Task ModerationScenario_KickUserChecksPermissionsAndRemovesPlayer()
    {
        // Arrange
        var redis = new InMemoryRedisFake();
        var hub = CreateHubContextMock();
        var ownerId = Guid.NewGuid();
        var player2Id = Guid.NewGuid();

        var createSlice = new CreateGameSlice();
        var joinHandler = new JoinGame.Handler(_db, redis.Multiplexer, hub);
        var kickHandler = new KickUser.Handler(_db, redis.Multiplexer, hub);

        var created = await createSlice.Handle(
            new CreateGameSlice.Request("Лобби", new RoomOptions { MaxPlayers = 3, QuestionChunkSize = 5, QuestionTimeLimit = 30 }),
            redis.Multiplexer,
            ownerId,
            CancellationToken.None);
        var gameId = created.Value.GameId;
        await joinHandler.HandleAsync(new JoinGame.Request(gameId), player2Id, CancellationToken.None);

        // Act
        var selfKick = await kickHandler.HandleAsync(new KickUser.Request(gameId, ownerId), ownerId, CancellationToken.None);
        var nonOwnerKick = await kickHandler.HandleAsync(new KickUser.Request(gameId, ownerId), player2Id, CancellationToken.None);
        var validKick = await kickHandler.HandleAsync(new KickUser.Request(gameId, player2Id), ownerId, CancellationToken.None);
        var kickAgain = await kickHandler.HandleAsync(new KickUser.Request(gameId, player2Id), ownerId, CancellationToken.None);

        // Assert
        Assert.True(selfKick.IsError);
        Assert.Equal(ErrorType.Validation, selfKick.FirstError.Type);
        Assert.True(nonOwnerKick.IsError);
        Assert.Equal(ErrorType.Forbidden, nonOwnerKick.FirstError.Type);
        Assert.False(validKick.IsError);
        Assert.True(kickAgain.IsError);
        Assert.Equal(ErrorType.NotFound, kickAgain.FirstError.Type);
    }

    public void Dispose()
    {
        _db.Dispose();
    }
}
