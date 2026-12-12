namespace ExpenseTracker.Domain.Entities;

public class SharedExpense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupId { get; set; }
    public ExpenseGroup? Group { get; set; }
    public string Description { get; set; } = string.Empty;

    // Amount and Shares are always stored in the group's currency.
    public decimal Amount { get; set; }
    public decimal OriginalAmount { get; set; }
    public string OriginalCurrency { get; set; } = "UAH";
    public decimal ExchangeRate { get; set; } = 1m;
    public DateOnly RateDate { get; set; }

    public string PaidByUserId { get; set; } = string.Empty;
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<ExpenseShare> Shares { get; set; } = new List<ExpenseShare>();

    // Receipt metadata
    public string? ReceiptKey { get; set; }
    public string? ReceiptContentType { get; set; }
    public string? ReceiptFileName { get; set; }
}