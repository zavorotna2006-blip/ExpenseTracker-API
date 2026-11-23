namespace ExpenseTracker.Domain.Entities;

public class ExpenseShare
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExpenseId { get; set; }
    public SharedExpense? Expense { get; set; }
    public string UserId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}
