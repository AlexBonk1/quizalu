


using ErrorOr;
using Quizalu.Server.Abstractions.Repositories;
using Quizalu.Server.Domain;

namespace Quizalu.Server.Repositories;

public class CategoryRepository : ICategoryRepository
{
    private readonly List<Category> _categories = new();
    private readonly List<string> _names = new();

    public Task<ErrorOr<IEnumerable<string>>> GetAllCategoryNamesAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult<ErrorOr<IEnumerable<string>>>(_names);
    }

    public Task<ErrorOr<IEnumerable<Category>>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult<ErrorOr<IEnumerable<Category>>>(_categories);
    }

    public Task<ErrorOr<Category>> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var category = _categories.FirstOrDefault(c => c.Name.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (category == null)
            return Task.FromResult<ErrorOr<Category>>(Error.NotFound("Category.NotFound", "Category not found."));
        return Task.FromResult<ErrorOr<Category>>(category);
    }

    public Task<ErrorOr<Category>> AddAsync(Category category, CancellationToken cancellationToken = default)
    {
        _categories.Add(category);
        if (!_names.Contains(category.Name))
            _names.Add(category.Name);
        return Task.FromResult<ErrorOr<Category>>(category);
    }

    public Task<ErrorOr<Updated>> UpdateAsync(Category category, CancellationToken cancellationToken = default)
    {
        var existing = _categories.FirstOrDefault(c => c.Name.Equals(category.Name, StringComparison.OrdinalIgnoreCase));
        if (existing == null)
            return Task.FromResult<ErrorOr<Updated>>(Error.NotFound("Category.NotFound", "Category not found."));
        
        return Task.FromResult<ErrorOr<Updated>>(Result.Updated);
    }

    public Task<ErrorOr<Deleted>> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var existing = _categories.FirstOrDefault(c => c.Name.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (existing == null)
            return Task.FromResult<ErrorOr<Deleted>>(Error.NotFound("Category.NotFound", "Category not found."));
        
        _categories.Remove(existing);
        _names.Remove(id);
        return Task.FromResult<ErrorOr<Deleted>>(Result.Deleted);
    }
}