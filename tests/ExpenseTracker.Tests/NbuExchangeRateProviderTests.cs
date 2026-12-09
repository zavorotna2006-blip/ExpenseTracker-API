using System.Net;
using System.Text;
using ExpenseTracker.Infrastructure.Currency;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace ExpenseTracker.Tests;

public class NbuExchangeRateProviderTests
{
    private static readonly DateOnly TestDate = new(2026, 11, 27);
    private static readonly TimeProvider FixedClock = new TestTimeProvider(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));

    private static NbuExchangeRateProvider Create(StubHttpMessageHandler handler)
    {
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://bank.gov.ua/") };
        return new NbuExchangeRateProvider(client, new MemoryCache(new MemoryCacheOptions()),
            Options.Create(new NbuOptions()), FixedClock);
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static string RateJson(string code, decimal rate) =>
        $"[{{\"cc\":\"{code}\",\"rate\":{rate.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}]";

    [Test]
    public async Task ReadsRateAndUsesDateInRequest()
    {
        var handler = new StubHttpMessageHandler(_ => Json(RateJson("EUR", 49.5m)));
        var rate = await Create(handler).GetRateAsync("eur", "UAH", TestDate);
        Assert.That(rate, Is.EqualTo(49.5m));
        Assert.That(handler.Requests, Has.Count.EqualTo(1));
        Assert.That(handler.Requests[0], Does.Contain("valcode=EUR").And.Contain("date=20261127"));
    }

    [Test]
    public async Task CrossRateIsCalculatedThroughUah()
    {
        var handler = new StubHttpMessageHandler(request =>
            request.RequestUri!.Query.Contains("valcode=EUR") ? Json(RateJson("EUR", 50m)) : Json(RateJson("USD", 40m)));
        var rate = await Create(handler).GetRateAsync("EUR", "USD", TestDate);
        Assert.That(rate, Is.EqualTo(1.25m));
        Assert.That(handler.Requests, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task RepeatedRequestUsesCache()
    {
        var handler = new StubHttpMessageHandler(_ => Json(RateJson("EUR", 50m)));
        var provider = Create(handler);
        _ = await provider.GetRateAsync("EUR", "UAH", TestDate);
        _ = await provider.GetRateAsync("EUR", "UAH", TestDate);
        Assert.That(handler.Requests, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task SameCurrencyDoesNotCallNbu()
    {
        var handler = new StubHttpMessageHandler(_ => Json("[]"));
        var rate = await Create(handler).GetRateAsync("UAH", "UAH", TestDate);
        Assert.That(rate, Is.EqualTo(1m));
        Assert.That(handler.Requests, Is.Empty);
    }

    [Test]
    public void EmptyNbuResponseReportsMissingRate()
    {
        var handler = new StubHttpMessageHandler(_ => Json("[]"));
        var provider = Create(handler);
        Assert.ThrowsAsync<ExpenseTracker.Application.Contracts.ExchangeRateNotFoundException>(
            () => provider.GetRateAsync("EUR", "UAH", TestDate));
    }

    [Test]
    public void HttpErrorIsConvertedToServiceUnavailableException()
    {
        var handler = new StubHttpMessageHandler(_ => Json("service unavailable", HttpStatusCode.InternalServerError));
        var provider = Create(handler);
        Assert.ThrowsAsync<ExpenseTracker.Application.Contracts.ExchangeRateUnavailableException>(
            () => provider.GetRateAsync("EUR", "UAH", TestDate));
    }

    [Test]
    public void InvalidJsonIsConvertedToServiceUnavailableException()
    {
        var handler = new StubHttpMessageHandler(_ => Json("<not-json>"));
        var provider = Create(handler);
        Assert.ThrowsAsync<ExpenseTracker.Application.Contracts.ExchangeRateUnavailableException>(
            () => provider.GetRateAsync("EUR", "UAH", TestDate));
    }

    [Test]
    public void NetworkFailureIsConvertedToServiceUnavailableException()
    {
        var handler = new StubHttpMessageHandler(_ => throw new HttpRequestException("network is down"));
        var provider = Create(handler);
        Assert.ThrowsAsync<ExpenseTracker.Application.Contracts.ExchangeRateUnavailableException>(
            () => provider.GetRateAsync("EUR", "UAH", TestDate));
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        public List<string> Requests { get; } = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.ToString());
            return Task.FromResult(responseFactory(request));
        }
    }

    private sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
