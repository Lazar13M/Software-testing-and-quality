using Microsoft.EntityFrameworkCore;
using LibraryManagement.Server.Data;
using LibraryManagement.Server.Models;

namespace LibraryManagement.Server.Services;

public class ReservationService : IReservationService
{
    private readonly LibraryDbContext _context;

    public ReservationService(LibraryDbContext context)
    {
        _context = context;
    }

    public async Task<Reservation> ReserveBook(int memberId, int bookId)
    {
        var book = await _context.Books.FindAsync(bookId)
            ?? throw new ArgumentException("Book not found.");

        var member = await _context.Members.FindAsync(memberId)
            ?? throw new ArgumentException("Member not found.");

        var hasActiveLoan = await _context.Loans
            .AnyAsync(l => l.BookId == bookId && l.MemberId == memberId && l.ReturnDate == null);

        if (hasActiveLoan)
            throw new InvalidOperationException("Member already has an active loan for this book.");

        var alreadyReserved = await _context.Reservations
            .AnyAsync(r => r.BookId == bookId && r.MemberId == memberId && r.Status == ReservationStatus.Pending);

        if (alreadyReserved)
            throw new InvalidOperationException("Member already has a pending reservation for this book.");

        if (book.AvailableCopies > 0)
        {
            var activeLoansCount = await _context.Loans
                .CountAsync(l => l.MemberId == memberId && l.ReturnDate == null);

            var hasOverdue = await _context.Loans
                .AnyAsync(l => l.MemberId == memberId && l.ReturnDate == null && l.DueDate < DateTime.UtcNow);

            if (activeLoansCount >= 5)
                throw new InvalidOperationException("Member has reached the maximum loan limit of 5 books.");

            if (hasOverdue)
                throw new InvalidOperationException("Member has overdue books and cannot borrow until they are returned.");

            var loan = new Loan
            {
                BookId = bookId,
                MemberId = memberId,
                LoanDate = DateTime.UtcNow,
                DueDate = DateTime.UtcNow.AddDays(14)
            };

            book.AvailableCopies--;
            _context.Loans.Add(loan);

            var fulfilledReservation = new Reservation
            {
                BookId = bookId,
                MemberId = memberId,
                ReservationDate = DateTime.UtcNow,
                Status = ReservationStatus.Fulfilled
            };

            _context.Reservations.Add(fulfilledReservation);
            await _context.SaveChangesAsync();
            return fulfilledReservation;
        }

        var reservation = new Reservation
        {
            BookId = bookId,
            MemberId = memberId,
            ReservationDate = DateTime.UtcNow,
            Status = ReservationStatus.Pending
        };

        _context.Reservations.Add(reservation);
        await _context.SaveChangesAsync();
        return reservation;
    }

    public async Task CancelReservation(int reservationId)
    {
        var reservation = await _context.Reservations.FindAsync(reservationId)
            ?? throw new ArgumentException("Reservation not found.");

        if (reservation.Status != ReservationStatus.Pending)
            throw new InvalidOperationException("Only pending reservations can be cancelled.");

        reservation.Status = ReservationStatus.Cancelled;
        await _context.SaveChangesAsync();
    }

    public async Task<int> GetQueuePosition(int bookId, int memberId)
    {
        var pendingReservations = await _context.Reservations
            .Where(r => r.BookId == bookId && r.Status == ReservationStatus.Pending)
            .OrderBy(r => r.ReservationDate)
            .ToListAsync();

        var index = pendingReservations.FindIndex(r => r.MemberId == memberId);
        return index == -1 ? 0 : index + 1;
    }

    public async Task FulfillNextReservation(int bookId)
    {
        var nextReservation = await _context.Reservations
            .Where(r => r.BookId == bookId && r.Status == ReservationStatus.Pending)
            .OrderBy(r => r.ReservationDate)
            .FirstOrDefaultAsync();

        if (nextReservation == null)
            return;

        var book = await _context.Books.FindAsync(bookId);
        if (book == null || book.AvailableCopies <= 0)
            return;

        var hasActiveLoan = await _context.Loans
            .AnyAsync(l => l.BookId == bookId && l.MemberId == nextReservation.MemberId && l.ReturnDate == null);

        if (hasActiveLoan)
        {
            nextReservation.Status = ReservationStatus.Cancelled;
            return;
        }

        var loan = new Loan
        {
            BookId = bookId,
            MemberId = nextReservation.MemberId,
            LoanDate = DateTime.UtcNow,
            DueDate = DateTime.UtcNow.AddDays(14)
        };

        book.AvailableCopies--;
        nextReservation.Status = ReservationStatus.Fulfilled;

        _context.Loans.Add(loan);
    }

    public async Task<List<Reservation>> GetReservationQueue(int bookId)
    {
        return await _context.Reservations
            .Include(r => r.Member)
            .Where(r => r.BookId == bookId && r.Status == ReservationStatus.Pending)
            .OrderBy(r => r.ReservationDate)
            .ToListAsync();
    }
}
