using Quizalu.Server.Abstractions;

namespace Quizalu.Server.Infrastructure;


public class LocalAvatarStorageService : IAvatarStorageService
{
    private readonly string _storagePath;

    public LocalAvatarStorageService(string storagePath)
    {
        _storagePath = storagePath;
    }

    public Task<Stream> GetImageAsync(string fileName, CancellationToken cancellationToken = default)
    {
        var filePath = Path.Combine(_storagePath, fileName);

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Image '{fileName}' not found.");
        }

        var imageStream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
        return Task.FromResult<Stream>(imageStream);
    }

    public Task<string> SaveImageAsync(Stream imageStream, string fileName, CancellationToken cancellationToken = default)
    {
        var filePath = Path.Combine(_storagePath, fileName);

        using (var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write))
        {
            imageStream.CopyTo(fileStream);
        }
        return Task.FromResult(filePath);
    }
}