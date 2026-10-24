namespace Quizalu.Server.Abstractions;
public interface IAvatarStorageService
{
    Task<string> SaveImageAsync(Stream imageStream, string fileName, CancellationToken cancellationToken = default);
}