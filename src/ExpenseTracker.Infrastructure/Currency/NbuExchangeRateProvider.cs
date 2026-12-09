using System.Net;
using System.Text.Json;
using ExpenseTracker.Application.Contracts;
using ExpenseTracker.Application.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Polly.Timeout;

namespace ExpenseTracker.Infrastructure.Currency;

/// <summary>Typed NBU HTTP client. Rates are cached by currency and effective date.</summary>
public sealed class NbuExchangeRateProvider(
    HttpClient httpClient,
    IMemoryCache cache,
    IOptions<NbuOptions> options,
    TimeProvider timeProvider) : IExchangeRateProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<decimal> GetRateAsync(string fromCurrency, string toCurrency, DateOnly date, CancellationToken cancellationToken = default)
    {
        if (!CurrencyCodes.TryNormalize(fromCurrency, out var from))
            throw new ArgumentException("Некоректний код початкової валюти.", nameof(fromCurrency));
        if (!CurrencyCodes.TryNormalize(toCurrency, out var to))
            throw new ArgumentException("Некоректний код кінцевої валюти.", nameof(toCurrency));
        if (date == default)
            throw new ArgumentException("Дата курсу не може бути порожньою.", nameof(date));

        var today = GetKyivToday(timeProvider.GetUtcNow());
        var effectiveDate = date > today ? today : date;
        if (from == to) return 1m;

        var fromRate = await GetUahRateAsync(from, effectiveDate, cancellationToken);
        var toRate = await GetUahRateAsync(to, effectiveDate, cancellationToken);
        if (toRate == 0m) throw new ExchangeRateUnavailableException("НБУ повернув нульовий курс валюти.");
        return decimal.Round(fromRate / toRate, 6, MidpointRounding.AwayFromZero);
    }

    private async Task<decimal> GetUahRateAsync(string currency, DateOnly date, CancellationToken ct)
    {
        if (currency == "UAH") return 1m;
        var key = $"nbu-rate:{currency}:{date:yyyyMMdd}";
        if (cache.TryGetValue(key, out decimal cached)) return cached;

        try
        {
            var url = $"NBUStatService/v1/statdirectory/exchange?valcode={Uri.EscapeDataString(currency)}&date={date:yyyyMMdd}&json";
            using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new ExchangeRateNotFoundException($"Курс {currency} на дату {date:yyyy-MM-dd} не знайдено в НБУ.");
            if (!response.IsSuccessStatusCode)
                throw new ExchangeRateUnavailableException($"Сервіс НБУ повернув помилку {(int)response.StatusCode}.");

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var records = await JsonSerializer.DeserializeAsync<List<NbuRateRecord>>(stream, JsonOptions, ct);
            var record = records?.FirstOrDefault(x => string.Equals(x.CurrencyCode, currency, StringComparison.OrdinalIgnoreCase));
            if (record is null || record.Rate <= 0m)
                throw new ExchangeRateNotFoundException($"Курс {currency} на дату {date:yyyy-MM-dd} відсутній у відповіді НБУ.");

            var today = GetKyivToday(timeProvider.GetUtcNow());
            var duration = date == today
                ? TimeSpan.FromMinutes(Math.Max(1, options.Value.CurrentDayCacheMinutes))
                : TimeSpan.FromDays(Math.Max(1, options.Value.HistoricalCacheDays));
            cache.Set(key, record.Rate, duration);
            return record.Rate;
        }
        catch (ExchangeRateNotFoundException) { throw; }
        catch (ExchangeRateUnavailableException) { throw; }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or IOException or TimeoutRejectedException)
        {
            throw new ExchangeRateUnavailableException("Не вдалося отримати курс валют від НБУ. Спробуйте пізніше.", ex);
        }
    }

    private static DateOnly GetKyivToday(DateTimeOffset utcNow)
    {
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv"); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("FLE Standard Time"); }
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, zone).DateTime);
    }

    private sealed class NbuRateRecord
    {
        public NbuRateRecord() { }
        public string? Cc { get; set; }
        public decimal Rate { get; set; }
        public string? CurrencyCode => Cc;
    }
}
