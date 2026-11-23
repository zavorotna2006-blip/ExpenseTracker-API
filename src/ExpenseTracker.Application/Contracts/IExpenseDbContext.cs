using ExpenseTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Application.Contracts;

public interface IExpenseDbContext
{
    DbSet<ExpenseGroup> Groups { get; }
    DbSet<GroupMember> Members { get; }
    DbSet<SharedExpense> Expenses { get; }
    DbSet<ExpenseShare> Shares { get; }
    DbSet<DebtPayment> Payments { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
