using LibraryManagement.Server.Models;

namespace LibraryManagement.Server.Services;

public interface ILoanService
{
    Task<Loan> BorrowBook(int memberId, int bookId);
    Task<Loan> ReturnBook(int loanId);
    Task<List<Loan>> GetActiveLoans(int memberId);
    Task<List<Loan>> GetLoanHistory(int memberId);
    Task<decimal> GetFine(int loanId);
}
