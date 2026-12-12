
using ExpenseTracker.Application.Contracts;
using ExpenseTracker.Application.DTOs;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain.Entities;
using ExpenseTracker.Infrastructure.Persistence;
using ExpenseTracker.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace ExpenseTracker.Tests;

public class CurrencyExpenseServiceTests
{
    [Test]
    public async Task ForeignCurrencyExpenseIsStoredInGroupCurrencyAndBalanceUsesConvertedAmount()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ExpenseDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new ExpenseDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var group = new ExpenseGroup
        {
            Name = "Trip",
            OwnerId = "alice",
            Currency = "UAH"
        };

        group.Members.Add(new GroupMember { UserId = "alice" });
        group.Members.Add(new GroupMember { UserId = "bob" });

        db.Groups.Add(group);
        await db.SaveChangesAsync();

        var service = new ExpenseService(
            db,
            new FakeUserDirectory(),
            new FixedExchangeRateProvider(49.5m),
            new UnavailableFileStorageService());

        var result = await service.AddExpenseAsync(
            group.Id,
            "alice",
            new CreateExpenseRequest(
                "Hotel",
                100m,
                "alice",
                null,
                "EUR",
                new DateOnly(2026, 11, 27)));

        Assert.That(result.OriginalAmount, Is.EqualTo(100m));
        Assert.That(result.OriginalCurrency, Is.EqualTo("EUR"));
        Assert.That(result.ExchangeRate, Is.EqualTo(49.5m));
        Assert.That(result.Amount, Is.EqualTo(4950m));
        Assert.That(result.GroupCurrency, Is.EqualTo("UAH"));
        Assert.That(result.Shares.Sum(x => x.Amount), Is.EqualTo(4950m));

        var balances = await service.GetBalancesAsync(group.Id, "alice");

        Assert.That(balances, Has.Count.EqualTo(1));
        Assert.That(balances[0].DebtorUserId, Is.EqualTo("bob"));
        Assert.That(balances[0].Amount, Is.EqualTo(2475m));
    }

    [Test]
    public async Task GroupWithoutCurrencyDefaultsToUah()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ExpenseDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new ExpenseDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var service = new ExpenseService(
            db,
            new FakeUserDirectory(),
            new FixedExchangeRateProvider(1m),
            new UnavailableFileStorageService());

        var group = await service.CreateGroupAsync(
            "alice",
            new CreateGroupRequest("Friends", null));

        Assert.That(group.Currency, Is.EqualTo("UAH"));
    }

    private sealed class FixedExchangeRateProvider(decimal rate)
        : IExchangeRateProvider
    {
        public Task<decimal> GetRateAsync(
            string fromCurrency,
            string toCurrency,
            DateOnly date,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(rate);
        }
    }

    private sealed class FakeUserDirectory : IUserDirectory
    {
        public Task<string?> FindUserIdByEmailAsync(
            string email,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<string?>(null);
        }
    }
}
