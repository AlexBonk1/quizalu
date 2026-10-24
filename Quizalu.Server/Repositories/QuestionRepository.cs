using ErrorOr;
using Quizalu.Server.Abstractions.Repositories;
using Quizalu.Server.Domain;

namespace Quizalu.Server.Repositories;

public class QuestionRepository : IQuestionRepository
{
    private readonly List<Question> _questions = new();

    public Task<ErrorOr<IEnumerable<Question>>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult<ErrorOr<IEnumerable<Question>>>(_questions);
    }

    public Task<ErrorOr<Question>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var question = _questions.FirstOrDefault(q => q.Id == id);
        if (question == null)
            return Task.FromResult<ErrorOr<Question>>(Error.NotFound("Question.NotFound", "Question not found."));
        return Task.FromResult<ErrorOr<Question>>(question);
    }

    public Task<ErrorOr<IEnumerable<Question>>> GetRandomQuestionsAsync(int count, string? category = null, CancellationToken cancellationToken = default)
    {
        var randomQuestions = _questions.OrderBy(_ => Guid.NewGuid()).Take(count).ToList();
        return Task.FromResult<ErrorOr<IEnumerable<Question>>>(randomQuestions);
    }

    public Task<ErrorOr<Question>> AddAsync(Question question, CancellationToken cancellationToken = default)
    {
        _questions.Add(question);
        return Task.FromResult<ErrorOr<Question>>(question);
    }

    public Task<ErrorOr<Updated>> UpdateAsync(Question question, CancellationToken cancellationToken = default)
    {
        var existing = _questions.FirstOrDefault(q => q.Id == question.Id);
        if (existing == null)
            return Task.FromResult<ErrorOr<Updated>>(Error.NotFound("Question.NotFound", "Question not found."));
        
        _questions.Remove(existing);
        _questions.Add(question);
        return Task.FromResult<ErrorOr<Updated>>(Result.Updated);
    }

    public Task<ErrorOr<Deleted>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var existing = _questions.FirstOrDefault(q => q.Id == id);
        if (existing == null)
            return Task.FromResult<ErrorOr<Deleted>>(Error.NotFound("Question.NotFound", "Question not found."));
        
        _questions.Remove(existing);
        return Task.FromResult<ErrorOr<Deleted>>(Result.Deleted);
    }

    public Task<ErrorOr<Updated>> ReviewAsync(Guid id, bool isApproved, CancellationToken cancellationToken = default)
    {
        var existing = _questions.FirstOrDefault(q => q.Id == id);
        if (existing == null)
            return Task.FromResult<ErrorOr<Updated>>(Error.NotFound("Question.NotFound", "Question not found."));
        
        return Task.FromResult<ErrorOr<Updated>>(Result.Updated);
    }
}
