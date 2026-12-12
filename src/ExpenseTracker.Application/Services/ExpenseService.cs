
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ExpenseTracker.Domain.Contracts;
using ExpenseTracker.Application.Contracts;
using ExpenseTracker.Application.DTOs;
using ExpenseTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Application.Services;

public class ExpenseService(
    IExpenseDbContext db,
    IUserDirectory userDirectory,
    IExchangeRateProvider exchangeRates,
    IFileStorageService fileStorage)
{
    public async Task<GroupResponse> CreateGroupAsync(
        string ownerId,
        CreateGroupRequest request,
        CancellationToken ct = default)
    {
        var name = request.Name?.Trim();

        if (string.IsNullOrWhiteSpace(name) || name.Length > 100)
            throw new ArgumentException("Назва групи має містити від 1 до 100 символів.");

        var currency = NormalizeCurrency(request.Currency ?? "UAH");

        var emails = (request.MemberEmails ?? Array.Empty<string>())
            .Select(x => x.Trim().ToLowerInvariant())
            .Where(x => x.Length > 0)
            .ToList();

        if (emails.Count != emails.Distinct().Count())
            throw new ArgumentException("Адреси електронної пошти не повинні повторюватися.");

        if (emails.Count + 1 > 50)
            throw new ArgumentException("У групі може бути не більше 50 учасників.");

        var group = new ExpenseGroup
        {
            Name = name,
            OwnerId = ownerId,
            Currency = currency
        };

        group.Members.Add(new GroupMember { UserId = ownerId });

        foreach (var email in emails)
        {
            var userId = await FindUserByEmail(email, ct);

            if (userId == ownerId)
                continue;

            group.Members.Add(new GroupMember { UserId = userId });
        }

        db.Groups.Add(group);
        await db.SaveChangesAsync(ct);

        return MapGroup(group);
    }

    public async Task<GroupResponse> AddMemberAsync(
        Guid groupId,
        string actorId,
        string email,
        CancellationToken ct = default)
    {
        var group = await GetMemberGroup(groupId, actorId, ct);

        var userId = await FindUserByEmail(
            email.Trim().ToLowerInvariant(), ct);

        if (group.Members.Any(m => m.UserId == userId))
            throw new ArgumentException("Цей користувач уже є учасником групи.");

        if (group.Members.Count >= 50)
            throw new ArgumentException("У групі може бути не більше 50 учасників.");

        group.Members.Add(new GroupMember
        {
            GroupId = groupId,
            UserId = userId
        });

        await db.SaveChangesAsync(ct);

        return MapGroup(group);
    }

    public async Task<IReadOnlyList<GroupResponse>> GetGroupsAsync(
        string userId,
        CancellationToken ct = default)
    {
        var groups = await db.Groups
            .Include(g => g.Members)
            .Where(g => g.Members.Any(m => m.UserId == userId))
            .ToListAsync(ct);

        return groups.Select(MapGroup).ToList();
    }

    public async Task<GroupResponse> GetGroupAsync(
        Guid groupId,
        string userId,
        CancellationToken ct = default) =>
        MapGroup(await GetMemberGroup(groupId, userId, ct));

    public async Task<ExpenseResponse> AddExpenseAsync(
        Guid groupId,
        string actorId,
        CreateExpenseRequest request,
        CancellationToken ct = default)
    {
        var group = await GetMemberGroup(groupId, actorId, ct);

        if (string.IsNullOrWhiteSpace(request.Description) ||
            request.Description.Trim().Length > 200)
        {
            throw new ArgumentException(
                "Опис витрати є обов'язковим і не може перевищувати 200 символів.");
        }

        if (!CurrencyMath.IsValidAmount(request.Amount))
            throw new ArgumentException(
                "Сума має бути більшою за нуль і містити не більше двох знаків після коми.");

        if (!group.Members.Any(m => m.UserId == request.PaidByUserId))
            throw new ArgumentException("Платник має бути учасником групи.");

        var originalCurrency = NormalizeCurrency(request.Currency ?? group.Currency);
        var groupCurrency = NormalizeCurrency(group.Currency);

        var rateDate = request.Date ?? KyivDate.Today;

        if (rateDate == default)
            throw new ArgumentException("Потрібно вказати коректну дату витрати.");

        if (rateDate > KyivDate.Today)
            rateDate = KyivDate.Today;

        var members = group.Members
            .Select(m => m.UserId)
            .Distinct()
            .ToList();

        var originalShares = new Dictionary<string, decimal>();

        if (request.ExactShares is { Count: > 0 })
        {
            foreach (var item in request.ExactShares)
            {
                if (!members.Contains(item.Key) ||
                    item.Value < 0m ||
                    CurrencyMath.Round2(item.Value) != item.Value)
                {
                    throw new ArgumentException(
                        "Частки мають належати учасникам групи та бути невід'ємними сумами з двома знаками після коми.");
                }

                originalShares[item.Key] = item.Value;
            }

            if (CurrencyMath.Round2(originalShares.Values.Sum()) != request.Amount)
                throw new ArgumentException(
                    "Сума часток повинна дорівнювати початковій сумі витрати.");
        }

        decimal exchangeRate;

        try
        {
            exchangeRate = await exchangeRates.GetRateAsync(
                originalCurrency, groupCurrency, rateDate, ct);
        }
        catch (ExchangeRateNotFoundException ex)
        {
            throw new ArgumentException(ex.Message, ex);
        }

        var convertedAmount = CurrencyMath.Round2(
            request.Amount * exchangeRate);

        if (convertedAmount <= 0m)
            throw new ArgumentException(
                "Після конвертації сума витрати має бути більшою за нуль.");

        Dictionary<string, decimal> shares;

        if (originalShares.Count > 0)
        {
            shares = CurrencyMath.ConvertShares(
                originalShares,
                exchangeRate,
                convertedAmount)
                .ToDictionary(x => x.Key, x => x.Value);
        }
        else
        {
            shares = new Dictionary<string, decimal>();

            var each = decimal.Floor(
                convertedAmount / members.Count * 100m) / 100m;

            foreach (var member in members)
                shares[member] = each;

            var remainder = convertedAmount - each * members.Count;

            shares[members[0]] = CurrencyMath.Round2(
                shares[members[0]] + remainder);
        }

        var expense = new SharedExpense
        {
            GroupId = groupId,
            Description = request.Description.Trim(),
            Amount = convertedAmount,
            OriginalAmount = request.Amount,
            OriginalCurrency = originalCurrency,
            ExchangeRate = exchangeRate,
            RateDate = rateDate,
            PaidByUserId = request.PaidByUserId,
            OccurredAtUtc = request.Date.HasValue
                ? DateTime.SpecifyKind(
                    rateDate.ToDateTime(TimeOnly.MinValue),
                    DateTimeKind.Utc)
                : DateTime.UtcNow
        };

        foreach (var share in shares)
        {
            expense.Shares.Add(new ExpenseShare
            {
                UserId = share.Key,
                Amount = share.Value
            });
        }

        db.Expenses.Add(expense);

        await db.SaveChangesAsync(ct);

        return MapExpense(expense, groupCurrency);
    }

    public async Task<IReadOnlyList<ExpenseResponse>> GetExpensesAsync(
        Guid groupId,
        string userId,
        CancellationToken ct = default)
    {
        var group = await GetMemberGroup(groupId, userId, ct);

        var expenses = await db.Expenses
            .Include(e => e.Shares)
            .Where(e => e.GroupId == groupId)
            .OrderByDescending(e => e.OccurredAtUtc)
            .ToListAsync(ct);

        return expenses
            .Select(e => MapExpense(e, group.Currency))
            .ToList();
    }

    public async Task<IReadOnlyList<BalanceResponse>> GetBalancesAsync(
        Guid groupId,
        string userId,
        CancellationToken ct = default)
    {
        await GetMemberGroup(groupId, userId, ct);

        var expenses = await db.Expenses
            .Include(e => e.Shares)
            .Where(e => e.GroupId == groupId)
            .ToListAsync(ct);

        var payments = await db.Payments
            .Where(p => p.GroupId == groupId)
            .ToListAsync(ct);

        return BalanceCalculator.Calculate(expenses, payments);
    }

    public async Task<PaymentResponse> AddPaymentAsync(
        Guid groupId,
        string actorId,
        CreatePaymentRequest request,
        CancellationToken ct = default)
    {
        var group = await GetMemberGroup(groupId, actorId, ct);

        if (request.FromUserId == request.ToUserId)
            throw new ArgumentException("Не можна погашати борг перед самим собою.");

        if (!CurrencyMath.IsValidAmount(request.Amount))
            throw new ArgumentException(
                "Сума платежу має бути більшою за нуль і містити не більше двох знаків після коми.");

        if (!group.Members.Any(m => m.UserId == request.FromUserId) ||
            !group.Members.Any(m => m.UserId == request.ToUserId))
        {
            throw new ArgumentException(
                "Обидва користувачі мають бути учасниками групи.");
        }

        var expenses = await db.Expenses
            .Include(e => e.Shares)
            .Where(e => e.GroupId == groupId)
            .ToListAsync(ct);

        var payments = await db.Payments
            .Where(p => p.GroupId == groupId)
            .ToListAsync(ct);

        var debt = BalanceCalculator.Calculate(expenses, payments)
            .FirstOrDefault(b =>
                b.DebtorUserId == request.FromUserId &&
                b.CreditorUserId == request.ToUserId);

        if (debt is null || request.Amount > debt.Amount)
            throw new ArgumentException(
                "Платіж перевищує наявний борг або борг не знайдено.");

        var payment = new DebtPayment
        {
            GroupId = groupId,
            FromUserId = request.FromUserId,
            ToUserId = request.ToUserId,
            Amount = request.Amount,
            Note = request.Note?.Trim()
        };

        db.Payments.Add(payment);

        await db.SaveChangesAsync(ct);

        return new PaymentResponse(
            payment.Id,
            payment.FromUserId,
            payment.ToUserId,
            payment.Amount,
            payment.PaidAtUtc,
            payment.Note);
    }

    // Завантаження фото чека
    public async Task UploadReceiptAsync(
        Guid expenseId,
        string userId,
        Stream fileStream,
        string fileName,
        long fileLength,
        CancellationToken ct = default)
    {
        const long maxFileSize = 5 * 1024 * 1024;

        if (fileLength <= 0 || fileLength > maxFileSize)
            throw new ArgumentException(
                "Розмір файлу має бути від 1 байта до 5 МБ.");

        if (!fileStream.CanSeek)
            throw new ArgumentException(
                "Потік файлу повинен підтримувати переміщення.");

        var expense = await db.Expenses
            .FirstOrDefaultAsync(e => e.Id == expenseId, ct)
            ?? throw new KeyNotFoundException("Витрату не знайдено.");

        await GetMemberGroup(expense.GroupId, userId, ct);

        fileStream.Position = 0;

        var header = new byte[12];

        var bytesRead = await fileStream.ReadAsync(
            header.AsMemory(0, header.Length), ct);

        var isJpeg =
            bytesRead >= 3 &&
            header[0] == 0xFF &&
            header[1] == 0xD8 &&
            header[2] == 0xFF;

        var isPng =
            bytesRead >= 8 &&
            header[0] == 0x89 &&
            header[1] == 0x50 &&
            header[2] == 0x4E &&
            header[3] == 0x47 &&
            header[4] == 0x0D &&
            header[5] == 0x0A &&
            header[6] == 0x1A &&
            header[7] == 0x0A;

        var isWebp =
            bytesRead >= 12 &&
            header[0] == 0x52 &&
            header[1] == 0x49 &&
            header[2] == 0x46 &&
            header[3] == 0x46 &&
            header[8] == 0x57 &&
            header[9] == 0x45 &&
            header[10] == 0x42 &&
            header[11] == 0x50;

        var (extension, contentType) = isJpeg
            ? (".jpg", "image/jpeg")
            : isPng
                ? (".png", "image/png")
                : isWebp
                    ? (".webp", "image/webp")
                    : throw new ArgumentException(
                        "Дозволені лише зображення JPEG, PNG та WebP.");

        fileStream.Position = 0;

        var oldKey = expense.ReceiptKey;

        var newKey =
            $"receipts/{expenseId}/{Guid.NewGuid()}{extension}";

        await fileStorage.UploadAsync(
            fileStream, newKey, contentType, ct);

        expense.ReceiptKey = newKey;
        expense.ReceiptContentType = contentType;
        expense.ReceiptFileName = Path.GetFileName(fileName);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            try
            {
                await fileStorage.DeleteAsync(newKey, CancellationToken.None);
            }
            catch
            {
                // Не замінюємо початкову помилку збереження.
            }

            throw;
        }

        if (!string.IsNullOrWhiteSpace(oldKey))
            await fileStorage.DeleteAsync(oldKey, ct);
    }

    // Отримання тимчасового посилання на фото чека
    public async Task<string> GetReceiptUrlAsync(
        Guid expenseId,
        string userId,
        CancellationToken ct = default)
    {
        var expense = await db.Expenses
            .FirstOrDefaultAsync(e => e.Id == expenseId, ct)
            ?? throw new KeyNotFoundException("Витрату не знайдено.");

        await GetMemberGroup(expense.GroupId, userId, ct);

        if (string.IsNullOrWhiteSpace(expense.ReceiptKey))
            throw new KeyNotFoundException(
                "Чек для цієї витрати не знайдено.");

        return await fileStorage.GetPresignedUrlAsync(
            expense.ReceiptKey, ct);
    }

    // Видалення фото чека
    public async Task DeleteReceiptAsync(
        Guid expenseId,
        string userId,
        CancellationToken ct = default)
    {
        var expense = await db.Expenses
            .FirstOrDefaultAsync(e => e.Id == expenseId, ct)
            ?? throw new KeyNotFoundException("Витрату не знайдено.");

        await GetMemberGroup(expense.GroupId, userId, ct);

        if (string.IsNullOrWhiteSpace(expense.ReceiptKey))
            throw new KeyNotFoundException(
                "Чек для цієї витрати не знайдено.");

        var key = expense.ReceiptKey;

        expense.ReceiptKey = null;
        expense.ReceiptContentType = null;
        expense.ReceiptFileName = null;

        await db.SaveChangesAsync(ct);

        await fileStorage.DeleteAsync(key, ct);
    }

    private async Task<ExpenseGroup> GetMemberGroup(
        Guid id,
        string userId,
        CancellationToken ct)
    {
        var group = await db.Groups
            .Include(g => g.Members)
            .FirstOrDefaultAsync(g => g.Id == id, ct);

        if (group is null)
            throw new KeyNotFoundException("Групу не знайдено.");

        if (!group.Members.Any(m => m.UserId == userId))
            throw new UnauthorizedAccessException(
                "Доступ дозволено лише учасникам групи.");

        return group;
    }

    private async Task<string> FindUserByEmail(
        string email,
        CancellationToken ct) =>
        await userDirectory.FindUserIdByEmailAsync(email, ct)
        ?? throw new ArgumentException(
            $"Користувача з адресою {email} не знайдено.");

    private static string NormalizeCurrency(string? currency)
    {
        if (!CurrencyCodes.TryNormalize(currency, out var normalized))
            throw new ArgumentException(
                "Код валюти має складатися з трьох латинських літер, наприклад UAH, EUR, USD або PLN.");

        return normalized;
    }

    private static GroupResponse MapGroup(ExpenseGroup g) =>
        new(
            g.Id,
            g.Name,
            g.OwnerId,
            g.Members.Select(m => m.UserId).ToList(),
            g.Currency);

    private static ExpenseResponse MapExpense(
        SharedExpense e,
        string groupCurrency) =>
        new(
            e.Id,
            e.Description,
            e.Amount,
            e.PaidByUserId,
            e.OccurredAtUtc,
            e.Shares.Select(s =>
                new ShareResponse(s.UserId, s.Amount)).ToList(),
            e.OriginalAmount,
            e.OriginalCurrency,
            e.ExchangeRate,
            e.RateDate,
            groupCurrency,
            !string.IsNullOrWhiteSpace(e.ReceiptKey));
}
