using ErrorOr;
using NSubstitute;
using Quizalu.Server.Domain;
using Quizalu.Server.Domain.Services;

namespace Quizalu.Backend.Tests.Unit;

public class GameRoomUnitTests
{
    [Fact]
    public void Create_SetsInitialLobbyStateAndOwner()
    {
        // Arrange
        var ownerId = Guid.NewGuid();

        // Act
        var room = GameRoom.Create("История", ownerId);

        // Assert
        Assert.Equal("История", room.Name);
        Assert.Equal(ownerId, room.OwnerId);
        Assert.Equal(GameState.Lobby, room.State);
        Assert.Empty(room.Players);
        Assert.Empty(room.Questions);
        Assert.Equal(1, room.GlobalQuestionNumber);
        Assert.Equal(room.Options.QuestionTimeLimit / 4, room.Options.HintTimeLimit);
    }

    [Fact]
    public void AddPlayer_WhenUnderLimit_AddsUniquePlayersAndIgnoresDuplicates()
    {
        // Arrange
        var ownerId = Guid.NewGuid();
        var room = GameRoom.Create("Комната", ownerId);
        room.UpdateOptions(new RoomOptions { MaxPlayers = 2, QuestionTimeLimit = 40 });
        var p1 = new Player(ownerId, "Owner", "avatar1");
        var p2 = new Player(Guid.NewGuid(), "Player2", "avatar2");

        // Act
        var r1 = room.AddPlayer(p1);
        var rDup = room.AddPlayer(p1);
        var r2 = room.AddPlayer(p2);

        // Assert
        Assert.False(r1.IsError);
        Assert.False(rDup.IsError);
        Assert.False(r2.IsError);
        Assert.Equal(2, room.Players.Count);
    }

    [Fact]
    public void AddPlayer_WhenRoomIsFull_ReturnsConflictError()
    {
        // Arrange
        var room = GameRoom.Create("Комната", Guid.NewGuid());
        room.UpdateOptions(new RoomOptions { MaxPlayers = 1 });
        room.AddPlayer(new Player(Guid.NewGuid(), "P1", "a"));

        // Act
        var result = room.AddPlayer(new Player(Guid.NewGuid(), "P2", "b"));

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Conflict, result.FirstError.Type);
    }

    [Fact]
    public void RemovePlayer_RemovesExistingAndIgnoresMissing()
    {
        // Arrange
        var room = GameRoom.Create("Комната", Guid.NewGuid());
        var player = new Player(Guid.NewGuid(), "P1", "a");
        room.AddPlayer(player);

        // Act
        room.RemovePlayer(Guid.NewGuid());
        var countAfterMissing = room.Players.Count;
        room.RemovePlayer(player.Id);

        // Assert
        Assert.Equal(1, countAfterMissing);
        Assert.Empty(room.Players);
    }

    [Fact]
    public void StartGame_ByNonOwner_ReturnsForbidden()
    {
        // Arrange
        var room = GameRoom.Create("Комната", Guid.NewGuid());

        // Act
        var result = room.StartGame(Guid.NewGuid());

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Forbidden, result.FirstError.Type);
    }

    [Fact]
    public void StartGame_WithoutQuestions_TransitionsToNeedsMoreQuestions()
    {
        // Arrange
        var ownerId = Guid.NewGuid();
        var room = GameRoom.Create("Комната", ownerId);

        // Act
        var result = room.StartGame(ownerId);

        // Assert
        Assert.False(result.IsError);
        Assert.Equal(GameState.NeedsMoreQuestions, room.State);
    }

    [Fact]
    public void StartGame_WhenAlreadyInProgress_ReturnsValidationError()
    {
        // Arrange
        var ownerId = Guid.NewGuid();
        var room = GameRoom.Create("Комната", ownerId);
        room.LoadNextQuestionChunk([new Question(Guid.NewGuid(), "Q1", "A1")]);

        // Act
        var result = room.StartGame(ownerId);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.FirstError.Type);
    }

    [Fact]
    public void LoadNextQuestionChunk_EmptyChunk_FinishesGame()
    {
        // Arrange
        var room = GameRoom.Create("Комната", Guid.NewGuid());

        // Act
        var result = room.LoadNextQuestionChunk([]);

        // Assert
        Assert.False(result.IsError);
        Assert.Equal(GameState.Finished, room.State);
    }

    [Fact]
    public void LoadNextQuestionChunk_FiniteGameWithQuestions_ReturnsValidationError()
    {
        // Arrange
        var room = GameRoom.Create("Комната", Guid.NewGuid());
        room.UpdateOptions(new RoomOptions { FiniteQuestions = true });
        room.LoadNextQuestionChunk([new Question(Guid.NewGuid(), "Q1", "A1")]);

        // Act
        var result = room.LoadNextQuestionChunk([new Question(Guid.NewGuid(), "Q2", "A2")]);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.FirstError.Type);
    }

    [Fact]
    public void NextQuestion_WhenNotInProgress_ReturnsValidationError()
    {
        // Arrange
        var room = GameRoom.Create("Комната", Guid.NewGuid());

        // Act
        var result = room.NextQuestion();

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.FirstError.Type);
    }

    [Fact]
    public void AcceptAnswer_WithMockedChecker_WhenNotInProgress_ReturnsValidationError()
    {
        // Arrange
        var ownerId = Guid.NewGuid();
        var room = GameRoom.Create("Комната", ownerId);
        var checker = Substitute.For<IAnswerCheckerService>();
        var normalizer = Substitute.For<IAnswerNormalizerService>();

        // Act
        var result = room.AcceptAnswer(ownerId, "ответ", checker, normalizer);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.FirstError.Type);
        checker.DidNotReceiveWithAnyArgs().CheckAnswer(default!, default!, default!);
    }

    [Fact]
    public void AcceptAnswer_WhenPlayerMissing_ReturnsNotFound()
    {
        // Arrange
        var room = GameRoom.Create("Комната", Guid.NewGuid());
        room.LoadNextQuestionChunk([new Question(Guid.NewGuid(), "Q1", "A1")]);
        var checker = Substitute.For<IAnswerCheckerService>();
        var normalizer = Substitute.For<IAnswerNormalizerService>();

        // Act
        var result = room.AcceptAnswer(Guid.NewGuid(), "A1", checker, normalizer);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
    }

    [Fact]
    public void AcceptAnswer_WhenNoActiveQuestionState_ReturnsNotFound()
    {
        // Arrange
        var playerId = Guid.NewGuid();
        var room = GameRoom.Create("Комната", playerId);
        room.AddPlayer(new Player(playerId, "P1", "a"));
        room.LoadNextQuestionChunk([new Question(Guid.NewGuid(), "Q1", "A1")]);
        var checker = Substitute.For<IAnswerCheckerService>();
        var normalizer = Substitute.For<IAnswerNormalizerService>();

        // Act
        var result = room.AcceptAnswer(playerId, "A1", checker, normalizer);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
    }

    [Theory]
    [InlineData(10, 3, 0, 10)]
    [InlineData(10, 3, 1, 7)]
    [InlineData(10, 3, 2, 4)]
    [InlineData(10, 3, 3, 1)]
    [InlineData(10, 3, 4, 1)]
    public void ActiveQuestionState_CalculateCurrentReward_DecreasesAndFloorsAtOne(
        int basePoints, int penalty, int hintsUsed, int expectedReward)
    {
        // Arrange
        var state = new ActiveQuestionState("Космос", "космос", basePoints, penalty);
        for (int i = 0; i < hintsUsed; i++)
        {
            state.GetHint();
        }

        // Act
        var reward = state.CalculateCurrentReward();

        // Assert
        Assert.Equal(expectedReward, reward);
    }

    [Fact]
    public void ActiveQuestionState_GetHint_PreservesPunctuationAndRevealsFullAfterMaxHints()
    {
        // Arrange
        var state = new ActiveQuestionState("Ой, мороз!", "ой мороз", basePoints: 10, hintPenalty: 2, maxHints: 2);

        // Act
        var h1 = state.GetHint();
        var h2 = state.GetHint();
        var h3 = state.GetHint();

        // Assert
        Assert.Contains(",", h1);
        Assert.Contains("!", h1);
        Assert.Contains(",", h2);
        Assert.Equal("Ой, мороз!", h3);
        Assert.True(state.IsCorrectAnswer("ой мороз"));
        Assert.False(state.IsCorrectAnswer("другой"));
    }

    [Fact]
    public void FinishGame_WithMultiplePlayers_ReturnsHighestScorerId()
    {
        // Arrange
        var room = GameRoom.Create("Комната", Guid.NewGuid());
        var p1 = new Player(Guid.NewGuid(), "P1", "a");
        var p2 = new Player(Guid.NewGuid(), "P2", "b");
        p1.AddPoints(5);
        p2.AddPoints(15);
        room.AddPlayer(p1);
        room.AddPlayer(p2);

        // Act
        var winner = room.FinishGame();

        // Assert
        Assert.Equal(GameState.Finished, room.State);
        Assert.Equal(p2.Id, winner);
    }

    [Fact]
    public void FinishGame_WithoutPlayers_ReturnsEmptyGuid()
    {
        // Arrange
        var room = GameRoom.Create("Пустая", Guid.NewGuid());

        // Act
        var winner = room.FinishGame();

        // Assert
        Assert.Equal(Guid.Empty, winner);
    }
}
