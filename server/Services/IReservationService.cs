using LibraryManagement.Server.Models;

namespace LibraryManagement.Server.Services;

public interface IReservationService
{
    Task<Reservation> ReserveBook(int memberId, int bookId);
    Task CancelReservation(int reservationId);
    Task<int> GetQueuePosition(int bookId, int memberId);
    Task FulfillNextReservation(int bookId);
    Task<List<Reservation>> GetReservationQueue(int bookId);
}
