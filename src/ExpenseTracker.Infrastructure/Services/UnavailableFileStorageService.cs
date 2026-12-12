
using ExpenseTracker.Domain.Contracts;

namespace ExpenseTracker.Infrastructure.Services;

public class UnavailableFileStorageService : IFileStorageService
{
    public Task UploadAsync(
        Stream fileStream,
        string key,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        throw new StorageUnavailableException(
            "File storage is not configured.");
    }

    public Task<string> GetPresignedUrlAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        throw new StorageUnavailableException(
            "File storage is not configured.");
    }

    public Task DeleteAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        throw new StorageUnavailableException(
            "File storage is not configured.");
    }
}

public class StorageUnavailableException : Exception
{
    public StorageUnavailableException(string message)
        : base(message)
    {
    }
}

