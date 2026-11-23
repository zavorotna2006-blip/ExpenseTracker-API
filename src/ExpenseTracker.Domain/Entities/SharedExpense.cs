namespace ExpenseTracker.Domain.Entities;

public class SharedExpense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupId { get; set; }
    public ExpenseGroup? Group { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string PaidByUserId { get; set; } = string.Empty;
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<ExpenseShare> Shares { get; set; } = new List<ExpenseShare>();
}
