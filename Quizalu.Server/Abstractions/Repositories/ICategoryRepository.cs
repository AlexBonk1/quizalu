using ErrorOr;
using Quizalu.Server.Domain;

namespace Quizalu.Server.Abstractions.Repositories;

/// <summary>
/// Repository: CRUD for categories with ErrorOr
/// </summary>
public interface ICategoryRepository
{
    Task<ErrorOr<IEnumerable<Category>>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ErrorOr<Category>> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<ErrorOr<Category>> AddAsync(Category category, CancellationToken cancellationToken = default);
    Task<ErrorOr<Deleted>> DeleteAsync(string id, CancellationToken cancellationToken = default);
}