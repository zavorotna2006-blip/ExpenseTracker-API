

using Amazon.Runtime;
using Amazon.S3;
using ExpenseTracker.Application.Contracts;
using ExpenseTracker.Domain.Contracts;
using ExpenseTracker.Infrastructure.Currency;
using ExpenseTracker.Infrastructure.Persistence;
using ExpenseTracker.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Database
        services.AddDbContext<ExpenseDbContext>(options =>
            options.UseSqlite(
                configuration.GetConnectionString("Default")
                ?? "Data Source=expense-tracker.db"));

        services.AddScoped<IExpenseDbContext>(
            sp => sp.GetRequiredService<ExpenseDbContext>());

        services.AddScoped<IUserDirectory, IdentityUserDirectory>();

        // Currency service
        services.Configure<NbuOptions>(
            configuration.GetSection(NbuOptions.SectionName));

        services.AddMemoryCache();
        services.AddSingleton<TimeProvider>(TimeProvider.System);

        services.AddHttpClient<NbuExchangeRateProvider>((sp, client) =>
        {
            var settings = sp.GetRequiredService<IOptions<NbuOptions>>().Value;

            client.BaseAddress = new Uri(
                settings.BaseAddress,
                UriKind.Absolute);

            client.Timeout = Timeout.InfiniteTimeSpan;
        })
        .AddStandardResilienceHandler(options =>
        {
            options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
            options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
            options.Retry.MaxRetryAttempts = 3;
            options.Retry.Delay = TimeSpan.FromMilliseconds(500);
        });

        services.AddScoped<IExchangeRateProvider>(
            sp => sp.GetRequiredService<NbuExchangeRateProvider>());

        // S3 Object Storage configuration
        var storageEndpoint = configuration["StorageServiceUrl"];
        var storageRegion = configuration["StorageRegion"];
        var accessKeyId = configuration["Storage:AccessKeyId"];
        var secretAccessKey = configuration["Storage:SecretAccessKey"];
        var bucketName = configuration["Storage:BucketName"];

        var storageIsConfigured =
            !string.IsNullOrWhiteSpace(storageEndpoint) &&
            !string.IsNullOrWhiteSpace(storageRegion) &&
            !string.IsNullOrWhiteSpace(accessKeyId) &&
            !string.IsNullOrWhiteSpace(secretAccessKey) &&
            !string.IsNullOrWhiteSpace(bucketName);

        if (storageIsConfigured)
        {
            services.AddSingleton<IAmazonS3>(_ =>
            {
                var credentials = new BasicAWSCredentials(
                    accessKeyId!,
                    secretAccessKey!);

                var s3Config = new AmazonS3Config
                {
                    ServiceURL = storageEndpoint,
                    AuthenticationRegion = storageRegion,
                    ForcePathStyle = true
                };

                return new AmazonS3Client(credentials, s3Config);
            });

            services.AddScoped<IFileStorageService, S3FileStorageService>();
        }
        else
        {
            // Fallback when S3 storage is not configured
            services.AddScoped<IFileStorageService, UnavailableFileStorageService>();
        }

        return services;
    }
}
