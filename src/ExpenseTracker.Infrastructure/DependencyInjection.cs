using ExpenseTracker.Application.Contracts;
using ExpenseTracker.Infrastructure.Currency;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ExpenseDbContext>(options => options.UseSqlite(configuration.GetConnectionString("Default") ?? "Data Source=expense-tracker.db"));
        services.AddScoped<IExpenseDbContext>(sp => sp.GetRequiredService<ExpenseDbContext>());
        services.AddScoped<IUserDirectory, IdentityUserDirectory>();

        services.Configure<NbuOptions>(configuration.GetSection(NbuOptions.SectionName));
        services.AddMemoryCache();
        services.AddSingleton<TimeProvider>(TimeProvider.System);
        services.AddHttpClient<NbuExchangeRateProvider>((sp, client) =>
        {
            var settings = sp.GetRequiredService<IOptions<NbuOptions>>().Value;
            client.BaseAddress = new Uri(settings.BaseAddress, UriKind.Absolute);
            client.Timeout = Timeout.InfiniteTimeSpan; // Timeout is managed by the resilience pipeline.
        }).AddStandardResilienceHandler(options =>
        {
            options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
            options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
            options.Retry.MaxRetryAttempts = 3;
            options.Retry.Delay = TimeSpan.FromMilliseconds(500);
        });
        services.AddScoped<IExchangeRateProvider>(sp => sp.GetRequiredService<NbuExchangeRateProvider>());
        return services;
    }
}
