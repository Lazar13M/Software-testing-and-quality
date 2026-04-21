using Microsoft.AspNetCore.Mvc;
using LibraryManagement.Server.Services;

namespace LibraryManagement.Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LoansController : ControllerBase
{
    private readonly ILoanService _loanService;

    public LoansController(ILoanService loanService)
    {
        _loanService = loanService;
    }

    [HttpGet("active/{memberId}")]
    public async Task<IActionResult> GetActiveLoans(int memberId)
    {
        var loans = await _loanService.GetActiveLoans(memberId);
        return Ok(loans);
    }

    [HttpGet("history/{memberId}")]
    public async Task<IActionResult> GetLoanHistory(int memberId)
    {
        var loans = await _loanService.GetLoanHistory(memberId);
        return Ok(loans);
    }

    [HttpPost("borrow")]
    public async Task<IActionResult> Borrow([FromBody] BorrowRequest request)
    {
        try
        {
            var loan = await _loanService.BorrowBook(request.MemberId, request.BookId);
            return Ok(loan);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPost("return/{loanId}")]
    public async Task<IActionResult> Return(int loanId)
    {
        try
        {
            var loan = await _loanService.ReturnBook(loanId);
            return Ok(loan);
        }
        catch (ArgumentException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpGet("{loanId}/fine")]
    public async Task<IActionResult> GetFine(int loanId)
    {
        try
        {
            var fine = await _loanService.GetFine(loanId);
            return Ok(new { fineAmount = fine });
        }
        catch (ArgumentException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    public record BorrowRequest(int MemberId, int BookId);
}
