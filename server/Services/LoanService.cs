using Microsoft.EntityFrameworkCore;
using LibraryManagement.Server.Data;
using LibraryManagement.Server.Models;

namespace LibraryManagement.Server.Services;

public class LoanService : ILoanService
{
    private readonly LibraryDbContext _context;
    private readonly IFineCalculationService _fineService;
    private readonly IReservationService _reservationService;

    public LoanService(LibraryDbContext context, IFineCalculationService fineService, IReservationService reservationService)
    {
        _context = context;
        _fineService = fineService;
        _reservationService = reservationService;
    }

    private const int MaxLoansPerMember = 5;

    public async Task<Loan> BorrowBook(int memberId, int bookId)
    {
        var book = await _context.Books.FindAsync(bookId)
            ?? throw new ArgumentException("Book not found.");

        var member = await _context.Members.FindAsync(memberId)
            ?? throw new ArgumentException("Member not found.");

        if (book.AvailableCopies <= 0)
            throw new InvalidOperationException("No available copies of this book.");

        var hasActiveLoan = await _context.Loans
            .AnyAsync(l => l.MemberId == memberId && l.BookId == bookId && l.ReturnDate == null);

        if (hasActiveLoan)
            throw new InvalidOperationException("Member already has an active loan for this book.");

        var activeLoansCount = await _context.Loans
            .CountAsync(l => l.MemberId == memberId && l.ReturnDate == null);

        if (activeLoansCount >= MaxLoansPerMember)
            throw new InvalidOperationException($"Member has reached the maximum loan limit of {MaxLoansPerMember} books.");

        var hasOverdueLoans = await _context.Loans
            .AnyAsync(l => l.MemberId == memberId && l.ReturnDate == null && l.DueDate < DateTime.UtcNow);

        if (hasOverdueLoans)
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
        await _context.SaveChangesAsync();

        loan.Book = book;
        loan.Member = member;
        return loan;
    }

    public async Task<Loan> ReturnBook(int loanId)
    {
        var loan = await _context.Loans
            .Include(l => l.Book)
            .Include(l => l.Member)
            .FirstOrDefaultAsync(l => l.Id == loanId)
            ?? throw new ArgumentException("Loan not found.");

        if (loan.ReturnDate != null)
            throw new InvalidOperationException("Book has already been returned.");

        loan.ReturnDate = DateTime.UtcNow;
        loan.FineAmount = _fineService.CalculateFine(loan.DueDate, loan.ReturnDate.Value);
        loan.Book.AvailableCopies++;

        await _reservationService.FulfillNextReservation(loan.BookId);

        await _context.SaveChangesAsync();

        return loan;
    }

    public async Task<List<Loan>> GetActiveLoans(int memberId)
    {
        return await _context.Loans
            .Include(l => l.Book)
            .Include(l => l.Member)
            .Where(l => l.MemberId == memberId && l.ReturnDate == null)
            .ToListAsync();
    }

    public async Task<List<Loan>> GetLoanHistory(int memberId)
    {
        return await _context.Loans
            .Include(l => l.Book)
            .Include(l => l.Member)
            .Where(l => l.MemberId == memberId)
            .OrderByDescending(l => l.LoanDate)
            .ToListAsync();
    }

    public async Task<decimal> GetFine(int loanId)
    {
        var loan = await _context.Loans.FindAsync(loanId)
            ?? throw new ArgumentException("Loan not found.");

        if (loan.ReturnDate != null)
            return loan.FineAmount;

        return _fineService.CalculateFine(loan.DueDate, DateTime.UtcNow);
    }
}
