namespace ExpenseTracker.Application.Contracts;

public interface IUserDirectory
{
    Task<string?> FindUserIdByEmailAsync(string email, CancellationToken cancellationToken = default);
}
