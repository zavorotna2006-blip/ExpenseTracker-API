
namespace ExpenseTracker.Domain.Contracts;

public interface IFileStorageService
{
    Task UploadAsync(
        Stream fileStream,
        string key,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<string> GetPresignedUrlAsync(
        string key,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string key,
        CancellationToken cancellationToken = default);
}
