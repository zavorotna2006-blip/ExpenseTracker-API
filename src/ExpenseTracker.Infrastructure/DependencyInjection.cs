using ExpenseTracker.Application.Contracts;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ExpenseTracker.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ExpenseDbContext>(options => options.UseSqlite(configuration.GetConnectionString("Default") ?? "Data Source=expense-tracker.db"));
        services.AddScoped<IExpenseDbContext>(sp => sp.GetRequiredService<ExpenseDbContext>());
        services.AddScoped<IUserDirectory, IdentityUserDirectory>();
        return services;
    }
}
