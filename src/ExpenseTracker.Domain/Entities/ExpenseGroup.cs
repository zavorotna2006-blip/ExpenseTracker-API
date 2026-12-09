namespace ExpenseTracker.Domain.Entities;

public class ExpenseGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public string Currency { get; set; } = "UAH";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<GroupMember> Members { get; set; } = new List<GroupMember>();
    public ICollection<SharedExpense> Expenses { get; set; } = new List<SharedExpense>();
    public ICollection<DebtPayment> Payments { get; set; } = new List<DebtPayment>();
}
