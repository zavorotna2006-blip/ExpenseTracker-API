namespace ExpenseTracker.Application.DTOs;

public record CreateGroupRequest(string Name, IReadOnlyCollection<string>? MemberEmails, string? Currency = null);
public record AddMemberRequest(string Email);
public record CreateExpenseRequest(
    string Description,
    decimal Amount,
    string PaidByUserId,
    IReadOnlyDictionary<string, decimal>? ExactShares,
    string? Currency = null,
    DateOnly? Date = null);
public record CreatePaymentRequest(string FromUserId, string ToUserId, decimal Amount, string? Note);
public record RegisterRequest(string Email, string Password, string? DisplayName);
public record LoginRequest(string Email, string Password);
