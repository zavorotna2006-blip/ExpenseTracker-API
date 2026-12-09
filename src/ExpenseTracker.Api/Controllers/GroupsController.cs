using System.Security.Claims;
using ExpenseTracker.Application.DTOs;
using ExpenseTracker.Application.Contracts;
using ExpenseTracker.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/groups")]
public class GroupsController(ExpenseService service) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpPost]
    public async Task<IActionResult> Create(CreateGroupRequest request, CancellationToken ct) => await Run(async () =>
    {
        var created = await service.CreateGroupAsync(UserId, request, ct);
        return CreatedAtAction(nameof(GetOne), new { id = created.Id }, created);
    });

    [HttpGet]
    public async Task<IActionResult> GetMine(CancellationToken ct) => await Run(async () => Ok(await service.GetGroupsAsync(UserId, ct)));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetOne(Guid id, CancellationToken ct) => await Run(async () => Ok(await service.GetGroupAsync(id, UserId, ct)));

    [HttpPost("{id:guid}/members")]
    public async Task<IActionResult> AddMember(Guid id, AddMemberRequest request, CancellationToken ct) => await Run(async () => Ok(await service.AddMemberAsync(id, UserId, request.Email, ct)));

    [HttpPost("{id:guid}/expenses")]
    public async Task<IActionResult> AddExpense(Guid id, CreateExpenseRequest request, CancellationToken ct) => await Run(async () => Ok(await service.AddExpenseAsync(id, UserId, request, ct)));

    [HttpGet("{id:guid}/expenses")]
    public async Task<IActionResult> GetExpenses(Guid id, CancellationToken ct) => await Run(async () => Ok(await service.GetExpensesAsync(id, UserId, ct)));

    [HttpGet("{id:guid}/balances")]
    public async Task<IActionResult> GetBalances(Guid id, CancellationToken ct) => await Run(async () => Ok(await service.GetBalancesAsync(id, UserId, ct)));

    [HttpPost("{id:guid}/payments")]
    public async Task<IActionResult> AddPayment(Guid id, CreatePaymentRequest request, CancellationToken ct) => await Run(async () => Ok(await service.AddPaymentAsync(id, UserId, request, ct)));

    private async Task<IActionResult> Run(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { error = ex.Message }); }
        catch (ExchangeRateUnavailableException ex) { return StatusCode(503, new { error = ex.Message }); }
    }
}
