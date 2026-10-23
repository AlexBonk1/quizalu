using Xunit;
using Quizalu.Server.Domain;
using ErrorOr;

namespace Quizalu.Unit.Domain;

public class DomainTests
{
    // 1. Добавление игроков больше чем в настройках (MaxPlayers)
    [Fact]
    public void AddPlayer_ExceedsMaxPlayers_ReturnsConflictError()
    {
        var ownerId = Guid.NewGuid();
        var room = GameRoom.Create("Test Room", ownerId);
        room.Options.MaxPlayers = 1;

        var owner = new Player(ownerId, "Owner", "url");
        var extraPlayer = new Player(Guid.NewGuid(), "Extra", "url");

        room.AddPlayer(owner);
        var result = room.AddPlayer(extraPlayer);

        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Conflict, result.FirstError.Type);
    }

    // 2. Удаление последнего игрока
    [Fact]
    public void RemovePlayer_LastPlayer_RoomBecomesEmpty()
    {
        var ownerId = Guid.NewGuid();
        var room = GameRoom.Create("Test Room", ownerId);
        var player = new Player(ownerId, "Owner", "url");

        room.AddPlayer(player);
        Assert.Single(room.Players);

        room.RemovePlayer(player.Id);
        Assert.Empty(room.Players);
    }

    // 3. Игра запускается не овнером (ошибка Forbidden)
    [Fact]
    public void StartGame_ByNonOwner_ReturnsForbiddenError()
    {
        var ownerId = Guid.NewGuid();
        var room = GameRoom.Create("Test Room", ownerId);
        var nonOwnerId = Guid.NewGuid();

        var result = room.StartGame(nonOwnerId);

        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Forbidden, result.FirstError.Type);
    }

    // 4. Игра запускается в неверном состоянии (например, уже в прогрессе)
    [Fact]
    public void StartGame_AlreadyInProgress_ReturnsValidationError()
    {
        var ownerId = Guid.NewGuid();
        var room = GameRoom.Create("Test Room", ownerId);
        var question = new Question(Guid.NewGuid(), "Q1", "A1");
        room.LoadNextQuestionChunk(new[] { question }); // переводит в InProgress

        var result = room.StartGame(ownerId);

        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.FirstError.Type);
    }

    // 5. Запрос следующего вопроса, но игра не в статусе InProgress (NeedsMoreQuestions)
    [Fact]
    public void NextQuestion_WhenNotInProgress_ReturnsValidationError()
    {
        var ownerId = Guid.NewGuid();
        var room = GameRoom.Create("Test Room", ownerId);
        // Room state is WaitingForPlayers

        var result = room.NextQuestion();

        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.FirstError.Type);
    }

    // 6. Загрузка чанка вопросов, когда игра конечная и уже имеет вопросы
    [Fact]
    public void LoadNextQuestionChunk_FiniteGameWithExistingQuestions_ReturnsValidationError()
    {
        var ownerId = Guid.NewGuid();
        var room = GameRoom.Create("Test Room", ownerId);
        var options = new RoomOptions { FiniteQuestions = true };
        room.UpdateOptions(options);
        var q1 = new Question(Guid.NewGuid(), "Q1", "A1");
        room.LoadNextQuestionChunk(new[] { q1 });

        var q2 = new Question(Guid.NewGuid(), "Q2", "A2");
        var result = room.LoadNextQuestionChunk(new[] { q2 });

        Assert.True(result.IsError);
        Assert.Equal(ErrorType.Validation, result.FirstError.Type);
    }

    // 7. Проверка начисления очков игроку (AddPoints)
    [Fact]
    public void Player_AddPoints_IncreasesScoreCorrectly()
    {
        var player = new Player(Guid.NewGuid(), "Test", "url");
        Assert.Equal(0, player.Score);

        player.AddPoints(10);
        Assert.Equal(10, player.Score);

        player.AddPoints(5);
        Assert.Equal(15, player.Score);
    }

    // 8. Проверка финиша с корректным победителем
    [Fact]
    public void FinishGame_DeterminesWinnerCorrectly()
    {
        var ownerId = Guid.NewGuid();
        var room = GameRoom.Create("Test Room", ownerId);
        
        var p1 = new Player(Guid.NewGuid(), "P1", "url");
        p1.AddPoints(10);
        var p2 = new Player(Guid.NewGuid(), "P2", "url");
        p2.AddPoints(25);

        room.AddPlayer(p1);
        room.AddPlayer(p2);

        var winnerId = room.FinishGame();

        Assert.Equal(GameState.Finished, room.State);
        Assert.Equal(p2.Id, winnerId);
    }

    // 9. Подсказки: слово из 1 буквы
    [Fact]
    public void ActiveQuestionState_SingleLetterWord_HintsBehavior()
    {
        var state = new ActiveQuestionState("А", basePoints: 10, hintPenalty: 2);
        
        string hint1 = state.GetHint();
        string hint2 = state.GetHint();
        string hint3 = state.GetHint();
        string hint4 = state.GetHint();
        string hint5 = state.GetHint(); // Больше 4 возвращает полное слово

        Assert.Equal("А", hint5);
    }

    // 10. Подсказки: слово из 30 букв
    [Fact]
    public void ActiveQuestionState_ThirtyLetterWord_HintsBehavior()
    {
        var word = new string('А', 30);
        var state = new ActiveQuestionState(word, basePoints: 100, hintPenalty: 10);

        string hint1 = state.GetHint();
        string hint2 = state.GetHint();
        string hint3 = state.GetHint();
        string hint4 = state.GetHint();
        string hint5 = state.GetHint(); // Больше 4 возвращает полное слово

        Assert.Equal(word, hint5);
    }

    // 11. Подсказки: 4 слова по 50 букв (предложение / длинная строка)
    [Fact]
    public void ActiveQuestionState_FourWordsOfFiftyLetters_HintsBehavior()
    {
        var singleWord50 = new string('Б', 50);
        var sentence = $"{singleWord50} {singleWord50} {singleWord50} {singleWord50}";
        var state = new ActiveQuestionState(sentence, basePoints: 200, hintPenalty: 20);

        for (int i = 0; i < 4; i++)
        {
            state.GetHint();
        }

        string hintAfter4 = state.GetHint(); // 5-й вызов (>4) должен вернуть полный ответ
        Assert.Equal(sentence, hintAfter4);
    }

    // 12. Функция подсчета наград (CalculateCurrentReward) с учетом штрафов за подсказки
    [Fact]
    public void ActiveQuestionState_CalculateCurrentReward_DecreasesWithHints()
    {
        var state = new ActiveQuestionState("Космос", basePoints: 10, hintPenalty: 3);

        // Без подсказок
        Assert.Equal(10, state.CalculateCurrentReward());

        // 1 подсказка
        state.GetHint();
        Assert.Equal(7, state.CalculateCurrentReward());

        // 2 подсказки
        state.GetHint();
        Assert.Equal(4, state.CalculateCurrentReward());

        // 3 подсказки
        state.GetHint();
        Assert.Equal(1, state.CalculateCurrentReward());

        // 4 подсказки (минимум всегда 1)
        state.GetHint();
        Assert.Equal(1, state.CalculateCurrentReward());
    }

    // 13. Проверка на правильность ответов (IsCorrectAnswer)
    [Fact]
    public void ActiveQuestionState_IsCorrectAnswer_ValidatesCorrectly()
    {
        var state = new ActiveQuestionState("Программирование");

        Assert.True(state.IsCorrectAnswer("Программирование"));
        Assert.False(state.IsCorrectAnswer("программирование"));
        Assert.False(state.IsCorrectAnswer("Другой ответ"));
    }

    // 14. Нулевые или некорректные аргументы при создании игры / игрока (проверка дефолтных значений или NPE)
    [Fact]
    public void GameRoom_Create_NullOrEmptyName_AllowedByDomainOrHandled()
    {
        var room = GameRoom.Create(string.Empty, Guid.NewGuid());
        Assert.Equal(string.Empty, room.Name);
        Assert.Equal(GameState.WaitingForPlayers, room.State);
    }

    // 15. Запуск игры, когда вопросов нет (переводит в статус NeedsMoreQuestions)
    [Fact]
    public void StartGame_NoQuestions_SetsStatusToNeedsMoreQuestions()
    {
        var ownerId = Guid.NewGuid();
        var room = GameRoom.Create("Test Room", ownerId);
        // Вопросов не добавляли

        var result = room.StartGame(ownerId);

        Assert.True(result.IsSuccess);
        Assert.Equal(GameState.NeedsMoreQuestions, room.State);
    }
}
