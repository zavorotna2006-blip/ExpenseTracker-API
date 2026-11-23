using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain.Entities;
using NUnit.Framework;

namespace ExpenseTracker.Tests;

public class BalanceCalculatorTests
{
    [Test]
    public void EqualSplit_CreatesExpectedDebtBetweenTwoMembers()
    {
        var expense = new SharedExpense { Amount = 100m, PaidByUserId = "alice", Shares = new List<ExpenseShare> { new() { UserId = "alice", Amount = 50m }, new() { UserId = "bob", Amount = 50m } } };
        var balances = BalanceCalculator.Calculate(new[] { expense }, Array.Empty<DebtPayment>());
        Assert.That(balances, Has.Count.EqualTo(1));
        Assert.That(balances[0].DebtorUserId, Is.EqualTo("bob"));
        Assert.That(balances[0].CreditorUserId, Is.EqualTo("alice"));
        Assert.That(balances[0].Amount, Is.EqualTo(50m));
    }

    [Test]
    public void Payment_ReducesOutstandingDebt()
    {
        var expense = new SharedExpense { Amount = 100m, PaidByUserId = "alice", Shares = new List<ExpenseShare> { new() { UserId = "alice", Amount = 50m }, new() { UserId = "bob", Amount = 50m } } };
        var payment = new DebtPayment { FromUserId = "bob", ToUserId = "alice", Amount = 20m };
        var balances = BalanceCalculator.Calculate(new[] { expense }, new[] { payment });
        Assert.That(balances.Single().Amount, Is.EqualTo(30m));
    }

    [Test]
    public void FullySettledExpense_HasNoOutstandingBalance()
    {
        var expense = new SharedExpense { Amount = 60m, PaidByUserId = "alice", Shares = new List<ExpenseShare> { new() { UserId = "alice", Amount = 30m }, new() { UserId = "bob", Amount = 30m } } };
        var payment = new DebtPayment { FromUserId = "bob", ToUserId = "alice", Amount = 30m };
        Assert.That(BalanceCalculator.Calculate(new[] { expense }, new[] { payment }), Is.Empty);
    }
}
