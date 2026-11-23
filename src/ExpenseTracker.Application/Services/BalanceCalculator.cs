using ExpenseTracker.Application.DTOs;
using ExpenseTracker.Domain.Entities;

namespace ExpenseTracker.Application.Services;

public static class BalanceCalculator
{
    // A positive net value means that the member should receive money.
    public static IReadOnlyList<BalanceResponse> Calculate(IEnumerable<SharedExpense> expenses, IEnumerable<DebtPayment> payments)
    {
        var net = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        void Add(string userId, decimal value) => net[userId] = net.GetValueOrDefault(userId) + value;

        foreach (var expense in expenses)
        {
            Add(expense.PaidByUserId, expense.Amount);
            foreach (var share in expense.Shares) Add(share.UserId, -share.Amount);
        }
        foreach (var payment in payments)
        {
            Add(payment.FromUserId, payment.Amount);
            Add(payment.ToUserId, -payment.Amount);
        }

        var creditors = net.Where(x => x.Value > 0.005m).Select(x => (Id: x.Key, Amount: x.Value)).OrderByDescending(x => x.Amount).ToList();
        var debtors = net.Where(x => x.Value < -0.005m).Select(x => (Id: x.Key, Amount: -x.Value)).OrderByDescending(x => x.Amount).ToList();
        var result = new List<BalanceResponse>();
        var i = 0; var j = 0;
        while (i < debtors.Count && j < creditors.Count)
        {
            var amount = Math.Min(debtors[i].Amount, creditors[j].Amount);
            if (amount > 0.005m) result.Add(new BalanceResponse(debtors[i].Id, creditors[j].Id, decimal.Round(amount, 2)));
            debtors[i] = (debtors[i].Id, debtors[i].Amount - amount);
            creditors[j] = (creditors[j].Id, creditors[j].Amount - amount);
            if (debtors[i].Amount <= 0.005m) i++;
            if (creditors[j].Amount <= 0.005m) j++;
        }
        return result;
    }
}
