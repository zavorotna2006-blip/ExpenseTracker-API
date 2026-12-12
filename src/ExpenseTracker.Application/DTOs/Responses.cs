namespace ExpenseTracker.Application.DTOs;

public record GroupResponse(
    Guid Id,
    string Name,
    string OwnerId,
    IReadOnlyCollection<string> MemberIds,
    string Currency
);

public record ExpenseResponse(
    Guid Id,
    string Description,
    decimal Amount,
    string PaidByUserId,
    DateTime OccurredAtUtc,
    IReadOnlyCollection<ShareResponse> Shares,
    decimal OriginalAmount,
    string OriginalCurrency,
    decimal ExchangeRate,
    DateOnly RateDate,
    string GroupCurrency,
    bool HasReceipt
);

public record ShareResponse(string UserId, decimal Amount);

public record BalanceResponse(
    string DebtorUserId,
    string CreditorUserId,
    decimal Amount
);

public record PaymentResponse(
    Guid Id,
    string FromUserId,
    string ToUserId,
    decimal Amount,
    DateTime PaidAtUtc,
    string? Note
);