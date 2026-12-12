
using System.Security.Claims;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.Api.Controllers;

public class UploadReceiptRequest
{
    public IFormFile? File { get; set; }
}

[ApiController]
[Authorize]
[Route("api/expenses")]
public class ExpensesController(ExpenseService service) : ControllerBase
{
    private const long MaxFileSize = 5 * 1024 * 1024;

    private string UserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpPut("{id:guid}/receipt")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(5 * 1024 * 1024 + 64 * 1024)]
    public async Task<IActionResult> UploadReceipt(
        Guid id,
        [FromForm] UploadReceiptRequest request,
        CancellationToken ct)
    {
        var file = request.File;

        if (file is null || file.Length == 0)
            return BadRequest(new { error = "Необхідно вибрати файл." });

        if (file.Length > MaxFileSize)
            return StatusCode(413, new
            {
                error = "Максимальний розмір файлу — 5 МБ."
            });

        return await Run(async () =>
        {
            await using var stream = file.OpenReadStream();

            await service.UploadReceiptAsync(
                id,
                UserId,
                stream,
                file.FileName,
                file.Length,
                ct);

            return NoContent();
        });
    }

    [HttpGet("{id:guid}/receipt")]
    public async Task<IActionResult> GetReceipt(
        Guid id,
        CancellationToken ct)
    {
        return await Run(async () =>
        {
            var url = await service.GetReceiptUrlAsync(id, UserId, ct);
            return Ok(new { url });
        });
    }

    [HttpDelete("{id:guid}/receipt")]
    public async Task<IActionResult> DeleteReceipt(
        Guid id,
        CancellationToken ct)
    {
        return await Run(async () =>
        {
            await service.DeleteReceiptAsync(id, UserId, ct);
            return NoContent();
        });
    }

    private async Task<IActionResult> Run(
        Func<Task<IActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, new { error = ex.Message });
        }
        catch (StorageUnavailableException ex)
        {
            return StatusCode(503, new { error = ex.Message });
        }
    }
}

