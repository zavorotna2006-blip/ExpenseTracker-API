using System.Globalization;

namespace ExpenseTracker.Application.Services;

public static class CurrencyCodes
{
    public static bool TryNormalize(string? value, out string code)
    {
        code = (value ?? string.Empty).Trim().ToUpperInvariant();
        return code.Length == 3 && code.All(c => c is >= 'A' and <= 'Z');
    }
}

public static class CurrencyMath
{
    public static decimal Round2(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static IReadOnlyDictionary<string, decimal> ConvertShares(
        IReadOnlyDictionary<string, decimal> shares,
        decimal exchangeRate,
        decimal convertedTotal)
    {
        var converted = shares.ToDictionary(x => x.Key, x => Round2(x.Value * exchangeRate));
        var difference = Round2(convertedTotal - converted.Values.Sum());
        if (difference != 0m && converted.Count > 0)
        {
            var largest = shares.OrderByDescending(x => x.Value).First().Key;
            converted[largest] = Round2(converted[largest] + difference);
        }
        return converted;
    }

    public static bool IsValidAmount(decimal value) => value > 0m && Round2(value) == value;
}

internal static class KyivDate
{
    public static DateOnly Today
    {
        get
        {
            TimeZoneInfo zone;
            try { zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv"); }
            catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("FLE Standard Time"); }
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        }
    }
}
