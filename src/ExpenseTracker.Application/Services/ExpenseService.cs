using ExpenseTracker.Application.Contracts;
using ExpenseTracker.Application.DTOs;
using ExpenseTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Application.Services;

public class ExpenseService(IExpenseDbContext db, IUserDirectory userDirectory)
{
    public async Task<GroupResponse> CreateGroupAsync(string ownerId, CreateGroupRequest request, CancellationToken ct = default)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) throw new ArgumentException("Назва групи має містити від 1 до 100 символів.");
        var emails = (request.MemberEmails ?? Array.Empty<string>()).Select(x => x.Trim().ToLowerInvariant()).Where(x => x.Length > 0).ToList();
        if (emails.Count != emails.Distinct().Count()) throw new ArgumentException("Адреси електронної пошти не повинні повторюватися.");
        if (emails.Count + 1 > 50) throw new ArgumentException("У групі може бути не більше 50 учасників.");
        var group = new ExpenseGroup { Name = name, OwnerId = ownerId };
        group.Members.Add(new GroupMember { UserId = ownerId });
        foreach (var email in emails)
        {
            var userId = await FindUserByEmail(email, ct);
            if (userId == ownerId) continue;
            group.Members.Add(new GroupMember { UserId = userId });
        }
        db.Groups.Add(group);
        await db.SaveChangesAsync(ct);
        return MapGroup(group);
    }

    public async Task<GroupResponse> AddMemberAsync(Guid groupId, string actorId, string email, CancellationToken ct = default)
    {
        var group = await GetMemberGroup(groupId, actorId, ct);
        var userId = await FindUserByEmail(email.Trim().ToLowerInvariant(), ct);
        if (group.Members.Any(m => m.UserId == userId)) throw new ArgumentException("Цей користувач уже є учасником групи.");
        if (group.Members.Count >= 50) throw new ArgumentException("У групі може бути не більше 50 учасників.");
        group.Members.Add(new GroupMember { GroupId = groupId, UserId = userId });
        await db.SaveChangesAsync(ct);
        return MapGroup(group);
    }

    public async Task<IReadOnlyList<GroupResponse>> GetGroupsAsync(string userId, CancellationToken ct = default)
    {
        var groups = await db.Groups.Include(g => g.Members).Where(g => g.Members.Any(m => m.UserId == userId)).ToListAsync(ct);
        return groups.Select(MapGroup).ToList();
    }

    public async Task<GroupResponse> GetGroupAsync(Guid groupId, string userId, CancellationToken ct = default) => MapGroup(await GetMemberGroup(groupId, userId, ct));

    public async Task<ExpenseResponse> AddExpenseAsync(Guid groupId, string actorId, CreateExpenseRequest request, CancellationToken ct = default)
    {
        var group = await GetMemberGroup(groupId, actorId, ct);
        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 200) throw new ArgumentException("Опис витрати є обов'язковим і не може перевищувати 200 символів.");
        if (request.Amount <= 0 || decimal.Round(request.Amount, 2) != request.Amount) throw new ArgumentException("Сума має бути більшою за нуль і містити не більше двох знаків після коми.");
        if (!group.Members.Any(m => m.UserId == request.PaidByUserId)) throw new ArgumentException("Платник має бути учасником групи.");
        var members = group.Members.Select(m => m.UserId).Distinct().ToList();
        var shares = new Dictionary<string, decimal>();
        if (request.ExactShares is { Count: > 0 })
        {
            foreach (var item in request.ExactShares)
            {
                if (!members.Contains(item.Key) || item.Value < 0 || decimal.Round(item.Value, 2) != item.Value) throw new ArgumentException("Частки мають належати учасникам групи та бути невід'ємними сумами з двома знаками після коми.");
                shares[item.Key] = item.Value;
            }
            if (decimal.Round(shares.Values.Sum(), 2) != request.Amount) throw new ArgumentException("Сума часток повинна дорівнювати загальній сумі витрати.");
        }
        else
        {
            var each = decimal.Floor(request.Amount / members.Count * 100) / 100;
            foreach (var member in members) shares[member] = each;
            var remainder = request.Amount - each * members.Count;
            shares[members[0]] += remainder;
        }
        var expense = new SharedExpense { GroupId = groupId, Description = request.Description.Trim(), Amount = request.Amount, PaidByUserId = request.PaidByUserId };
        foreach (var share in shares) expense.Shares.Add(new ExpenseShare { UserId = share.Key, Amount = share.Value });
        db.Expenses.Add(expense);
        await db.SaveChangesAsync(ct);
        return MapExpense(expense);
    }

    public async Task<IReadOnlyList<ExpenseResponse>> GetExpensesAsync(Guid groupId, string userId, CancellationToken ct = default)
    {
        await GetMemberGroup(groupId, userId, ct);
        var expenses = await db.Expenses.Include(e => e.Shares).Where(e => e.GroupId == groupId).OrderByDescending(e => e.OccurredAtUtc).ToListAsync(ct);
        return expenses.Select(MapExpense).ToList();
    }

    public async Task<IReadOnlyList<BalanceResponse>> GetBalancesAsync(Guid groupId, string userId, CancellationToken ct = default)
    {
        await GetMemberGroup(groupId, userId, ct);
        var expenses = await db.Expenses.Include(e => e.Shares).Where(e => e.GroupId == groupId).ToListAsync(ct);
        var payments = await db.Payments.Where(p => p.GroupId == groupId).ToListAsync(ct);
        return BalanceCalculator.Calculate(expenses, payments);
    }

    public async Task<PaymentResponse> AddPaymentAsync(Guid groupId, string actorId, CreatePaymentRequest request, CancellationToken ct = default)
    {
        var group = await GetMemberGroup(groupId, actorId, ct);
        if (request.FromUserId == request.ToUserId) throw new ArgumentException("Не можна погашати борг перед самим собою.");
        if (request.Amount <= 0 || decimal.Round(request.Amount, 2) != request.Amount) throw new ArgumentException("Сума платежу має бути більшою за нуль і містити не більше двох знаків після коми.");
        if (!group.Members.Any(m => m.UserId == request.FromUserId) || !group.Members.Any(m => m.UserId == request.ToUserId)) throw new ArgumentException("Обидва користувачі мають бути учасниками групи.");
        var expenses = await db.Expenses.Include(e => e.Shares).Where(e => e.GroupId == groupId).ToListAsync(ct);
        var payments = await db.Payments.Where(p => p.GroupId == groupId).ToListAsync(ct);
        var debt = BalanceCalculator.Calculate(expenses, payments).FirstOrDefault(b => b.DebtorUserId == request.FromUserId && b.CreditorUserId == request.ToUserId);
        if (debt is null || request.Amount > debt.Amount) throw new ArgumentException("Платіж перевищує наявний борг або борг не знайдено.");
        var payment = new DebtPayment { GroupId = groupId, FromUserId = request.FromUserId, ToUserId = request.ToUserId, Amount = request.Amount, Note = request.Note?.Trim() };
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);
        return new PaymentResponse(payment.Id, payment.FromUserId, payment.ToUserId, payment.Amount, payment.PaidAtUtc, payment.Note);
    }

    private async Task<ExpenseGroup> GetMemberGroup(Guid id, string userId, CancellationToken ct)
    {
        var group = await db.Groups.Include(g => g.Members).FirstOrDefaultAsync(g => g.Id == id, ct);
        if (group is null) throw new KeyNotFoundException("Групу не знайдено.");
        if (!group.Members.Any(m => m.UserId == userId)) throw new UnauthorizedAccessException("Доступ дозволено лише учасникам групи.");
        return group;
    }
    private async Task<string> FindUserByEmail(string email, CancellationToken ct)
    {
        // User IDs are resolved by the API's Identity-backed directory in the infrastructure layer.
        return await userDirectory.FindUserIdByEmailAsync(email, ct) ?? throw new ArgumentException($"Користувача з адресою {email} не знайдено.");
    }
    private static GroupResponse MapGroup(ExpenseGroup g) => new(g.Id, g.Name, g.OwnerId, g.Members.Select(m => m.UserId).ToList());
    private static ExpenseResponse MapExpense(SharedExpense e) => new(e.Id, e.Description, e.Amount, e.PaidByUserId, e.OccurredAtUtc, e.Shares.Select(s => new ShareResponse(s.UserId, s.Amount)).ToList());
}
