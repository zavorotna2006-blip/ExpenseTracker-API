using ExpenseTracker.Application.Contracts;
using Microsoft.AspNetCore.Identity;

namespace ExpenseTracker.Infrastructure.Persistence;

public class IdentityUserDirectory(UserManager<AppUser> users) : IUserDirectory
{
    public async Task<string?> FindUserIdByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByEmailAsync(email);
        return user?.Id;
    }
}
