using ExpenseTracker.Application.Contracts;
using ExpenseTracker.Domain.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Infrastructure.Persistence;

public class ExpenseDbContext(DbContextOptions<ExpenseDbContext> options)
    : IdentityDbContext<AppUser>(options), IExpenseDbContext
{
    public DbSet<ExpenseGroup> Groups => Set<ExpenseGroup>();
    public DbSet<GroupMember> Members => Set<GroupMember>();
    public DbSet<SharedExpense> Expenses => Set<SharedExpense>();
    public DbSet<ExpenseShare> Shares => Set<ExpenseShare>();
    public DbSet<DebtPayment> Payments => Set<DebtPayment>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ExpenseGroup>()
            .Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Entity<ExpenseGroup>()
            .Property(x => x.Currency)
            .HasMaxLength(3)
            .HasDefaultValue("UAH")
            .IsRequired();

        builder.Entity<GroupMember>()
            .HasIndex(x => new { x.GroupId, x.UserId })
            .IsUnique();

        builder.Entity<GroupMember>()
            .HasOne(x => x.Group)
            .WithMany(x => x.Members)
            .HasForeignKey(x => x.GroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<SharedExpense>()
            .Property(x => x.Amount)
            .HasPrecision(18, 2);

        builder.Entity<SharedExpense>()
            .Property(x => x.OriginalAmount)
            .HasPrecision(18, 2)
            .HasDefaultValue(0m);

        builder.Entity<SharedExpense>()
            .Property(x => x.OriginalCurrency)
            .HasMaxLength(3)
            .HasDefaultValue("UAH")
            .IsRequired();

        builder.Entity<SharedExpense>()
            .Property(x => x.ExchangeRate)
            .HasPrecision(18, 6)
            .HasDefaultValue(1m);

        builder.Entity<SharedExpense>()
            .Property(x => x.RateDate)
            .HasDefaultValueSql("'0001-01-01'");

        // Receipt metadata
        builder.Entity<SharedExpense>()
            .Property(x => x.ReceiptKey)
            .HasMaxLength(300);

        builder.Entity<SharedExpense>()
            .Property(x => x.ReceiptContentType)
            .HasMaxLength(50);

        builder.Entity<SharedExpense>()
            .Property(x => x.ReceiptFileName)
            .HasMaxLength(100);

        builder.Entity<SharedExpense>()
            .HasOne(x => x.Group)
            .WithMany(x => x.Expenses)
            .HasForeignKey(x => x.GroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<ExpenseShare>()
            .Property(x => x.Amount)
            .HasPrecision(18, 2);

        builder.Entity<ExpenseShare>()
            .HasOne(x => x.Expense)
            .WithMany(x => x.Shares)
            .HasForeignKey(x => x.ExpenseId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<DebtPayment>()
            .Property(x => x.Amount)
            .HasPrecision(18, 2);

        builder.Entity<DebtPayment>()
            .HasOne(x => x.Group)
            .WithMany(x => x.Payments)
            .HasForeignKey(x => x.GroupId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}