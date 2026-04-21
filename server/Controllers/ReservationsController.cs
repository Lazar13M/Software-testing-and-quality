using Microsoft.AspNetCore.Mvc;
using LibraryManagement.Server.Services;

namespace LibraryManagement.Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReservationsController : ControllerBase
{
    private readonly IReservationService _reservationService;

    public ReservationsController(IReservationService reservationService)
    {
        _reservationService = reservationService;
    }

    [HttpPost]
    public async Task<IActionResult> Reserve([FromBody] ReserveRequest request)
    {
        try
        {
            var reservation = await _reservationService.ReserveBook(request.MemberId, request.BookId);
            return Ok(reservation);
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

    [HttpDelete("{id}")]
    public async Task<IActionResult> Cancel(int id)
    {
        try
        {
            await _reservationService.CancelReservation(id);
            return NoContent();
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

    [HttpGet("queue/{bookId}")]
    public async Task<IActionResult> GetQueue(int bookId)
    {
        var queue = await _reservationService.GetReservationQueue(bookId);
        return Ok(queue);
    }

    public record ReserveRequest(int MemberId, int BookId);
}
