using ErrorOr;
using Quizalu.Server.Domain.Services;

namespace Quizalu.Server.Domain;

public enum GameState
{
    Lobby,
    InProgress,
    NeedsMoreQuestions, 
    Finished
}

public class RoomOptions
{
    public bool FiniteQuestions { get; set; } = true;
    public int MaxPlayers { get; set; } = 10;
    public int QuestionTimeLimit { get; set; } = 30;
    public int HintTimeLimit => QuestionTimeLimit / 4;
    public int QuestionChunkSize { get; set; } = 1000;
    public Guid? CategoryId { get; set; } = null;
    public int Difficulty { get; set; } = 0; // 0 = any, 1 = easy (1-3), 2 = medium (4-7), 3 = hard (8-10)
}

public class GameRoom
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Name { get; private set; }
    public RoomOptions Options { get; private set; }
    public Guid OwnerId { get; private set; }
    public GameState State { get; private set; } = GameState.Lobby;
    private readonly List<Player> _players = new();
    public IReadOnlyCollection<Player> Players => _players.AsReadOnly();
    private readonly List<Question> _questions = new();
    public IReadOnlyCollection<Question> Questions => _questions.AsReadOnly();
    public ActiveQuestionState? CurrentQuestionState { get; private set; } = null;
    public int CurrentQuestionIndex { get; private set; } = 0;
    
    public int GlobalQuestionNumber => (Options.QuestionChunkSize * CurrentChunk) + CurrentQuestionIndex + 1;
    
    private int CurrentChunk { get; set; } = 0;

    public Question? CurrentQuestion => _questions.ElementAtOrDefault(CurrentQuestionIndex);

    private GameRoom() { }

    public static GameRoom Create(string name, Guid ownerId)
    {
        return new GameRoom
        {
            Name = name,
            OwnerId = ownerId,
            Options = new RoomOptions(),
        };
    }
    public void UpdateOptions(RoomOptions newOptions)
    {
        Options = newOptions;
    }

    public ErrorOr<Success> AddPlayer(Player player)
    {
        if (_players.Count >= Options.MaxPlayers)
            return Error.Conflict("Maximum number of players reached.");

        if (_players.All(p => p.Id != player.Id))
            _players.Add(player);
        return Result.Success;
    }

    public void RemovePlayer(Guid playerId)
    {
        var player = _players.FirstOrDefault(p => p.Id == playerId);
        if (player != null)
        {
            _players.Remove(player);
        }

    }

    public ErrorOr<Success> StartGame(Guid requestedByPlayerId)
    {
        if (requestedByPlayerId != OwnerId)
            return Error.Forbidden("GameRoom.Forbidden", "Only the owner can start the game.");

        if (State != GameState.Lobby)
            return Error.Validation("GameRoom.InvalidState", "Game is already in progress or finished.");

        if (_questions.Count == 0)
        {
            State = GameState.NeedsMoreQuestions;
            return Result.Success;
        }

        State = GameState.InProgress;
        CurrentQuestionIndex = 0;
        return Result.Success;
    }

    public ErrorOr<ActiveQuestionState> NextQuestion()
    {
        if (State != GameState.InProgress)
            return Error.Validation("GameRoom.InvalidState", "Cannot move to the next question. Game is not in progress.");

        CurrentQuestionIndex++;

        if (CurrentQuestionIndex >= _questions.Count)
        {
            if (Options.FiniteQuestions)
            {
                FinishGame();
            }
            else
            {
                State = GameState.NeedsMoreQuestions;
            }
        }
        var question = CurrentQuestion;
        if(question == null)
        {
            return Error.NotFound("GameRoom.NoCurrentQuestion", "No current question available.");
        }
        var state = new ActiveQuestionState(question.Answer,question.NormalizedAnswer, question.Cost,1);
        return state;

    }
    public ErrorOr<Success> LoadNextQuestionChunk(IEnumerable<Question> newQuestions)
    {
        if (Options.FiniteQuestions && _questions.Count > 0)
            return Error.Validation("GameRoom.InvalidState", "Cannot load more chunks in a finite game.");

        var questionsList = newQuestions.ToList();
        if (questionsList.Count == 0)
        {
            FinishGame();
            return Result.Success;
        }

        _questions.Clear();  
        _questions.AddRange(questionsList);
        
        CurrentChunk++;
        CurrentQuestionIndex = 0;
        
        State = GameState.InProgress; 
        return Result.Success;
    }

    public ErrorOr<int> AcceptAnswer(Guid playerId, string submittedAnswer, IAnswerCheckerService checker, IAnswerNormalizerService normalizer)
    {
        if (State != GameState.InProgress)
            return Error.Validation("Game.NotInProgress", "Игра не идет.");

        var player = _players.FirstOrDefault(p => p.Id == playerId);
        if (player == null)
            return Error.NotFound("Player.NotFound", "Игрок не найден в комнате.");
        if (CurrentQuestionState == null)
            return Error.NotFound("Game.NoActiveQuestion", "Нет активного вопроса для проверки ответа.");
        bool isCorrect = checker.CheckAnswer(CurrentQuestionState.NormalizedAnswer, submittedAnswer,normalizer);

        if (!isCorrect)
        {
            return 0; 
        }

        // Вычисляем очки с учетом времени и подсказок
        int pointsAwarded = CurrentQuestionState.CalculateCurrentReward();
        
        player.AddPoints(pointsAwarded);

        return pointsAwarded; 
    }
    public Guid FinishGame()
    {
        State = GameState.Finished;
        var winner = _players.OrderByDescending(p => p.Score).FirstOrDefault();
        return winner?.Id ?? Guid.Empty;
    }
}