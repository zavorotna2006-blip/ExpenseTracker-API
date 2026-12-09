namespace ExpenseTracker.Application.Contracts;

/// <summary>Provides an exchange rate from one currency to another for a specified date.</summary>
public interface IExchangeRateProvider
{
    Task<decimal> GetRateAsync(string fromCurrency, string toCurrency, DateOnly date, CancellationToken cancellationToken = default);
}
