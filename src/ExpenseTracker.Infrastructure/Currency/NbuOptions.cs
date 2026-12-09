namespace ExpenseTracker.Infrastructure.Currency;

public sealed class NbuOptions
{
    public const string SectionName = "Nbu";
    public string BaseAddress { get; set; } = "https://bank.gov.ua/";
    public int HistoricalCacheDays { get; set; } = 30;
    public int CurrentDayCacheMinutes { get; set; } = 30;
}
