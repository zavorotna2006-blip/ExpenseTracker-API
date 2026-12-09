using ExpenseTracker.Application.Services;
using NUnit.Framework;

namespace ExpenseTracker.Tests;

public class CurrencyMathTests
{
    [TestCase("eur", true, "EUR")]
    [TestCase(" USD ", true, "USD")]
    [TestCase("EURO", false, "EURO")]
    [TestCase("E1R", false, "E1R")]
    public void CurrencyCodeIsNormalized(string input, bool expectedValid, string expectedCode)
    {
        var valid = CurrencyCodes.TryNormalize(input, out var code);
        Assert.That(valid, Is.EqualTo(expectedValid));
        Assert.That(code, Is.EqualTo(expectedCode));
    }

    [Test]
    public void RoundsMidpointAwayFromZero() => Assert.That(CurrencyMath.Round2(0.025m), Is.EqualTo(0.03m));

    [Test]
    public void ConvertedSharesAlwaysMatchConvertedExpenseTotal()
    {
        var original = new Dictionary<string, decimal> { ["first"] = 3.33m, ["second"] = 3.33m, ["third"] = 3.34m };
        var converted = CurrencyMath.ConvertShares(original, 1.5m, 15m);
        Assert.That(converted.Values.Sum(), Is.EqualTo(15m));
    }
}
