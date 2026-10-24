using ErrorOr;
using Quizalu.Server.Domain;

namespace Quizalu.Server.Abstractions.Repositories;

public interface IQuestionRepository
{
    Task<ErrorOr<IEnumerable<Question>>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ErrorOr<Question>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ErrorOr<IEnumerable<Question>>> GetRandomQuestionsAsync(int count, string? category = null, CancellationToken cancellationToken = default);
    Task<ErrorOr<Question>> AddAsync(Question question, CancellationToken cancellationToken = default);
    Task<ErrorOr<Updated>> UpdateAsync(Question question, CancellationToken cancellationToken = default);
    Task<ErrorOr<Deleted>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ErrorOr<Updated>> ReviewAsync(Guid id, bool isApproved, CancellationToken cancellationToken = default);
}