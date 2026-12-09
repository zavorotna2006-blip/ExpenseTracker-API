namespace ExpenseTracker.Application.Contracts;

public sealed class ExchangeRateUnavailableException : Exception
{
    public ExchangeRateUnavailableException(string message, Exception? innerException = null)
        : base(message, innerException) { }
}

public sealed class ExchangeRateNotFoundException : Exception
{
    public ExchangeRateNotFoundException(string message) : base(message) { }
}
