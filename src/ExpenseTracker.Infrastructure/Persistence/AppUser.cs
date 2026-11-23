using Microsoft.AspNetCore.Identity;
namespace ExpenseTracker.Infrastructure.Persistence;
public class AppUser : IdentityUser { public string? DisplayName { get; set; } }
