using LibraryManagement.Server.Models;
using LibraryManagement.Server.Services;

namespace LibraryManagement.Tests;

[TestFixture]
public class LoanServiceTests : TestBase
{
    private LoanService _sut = null!;
    private FineCalculationService _fineService = null!;
    private ReservationService _reservationService = null!;

    [SetUp]
    public void SetUp()
    {
        _fineService = new FineCalculationService();
        _reservationService = new ReservationService(Context);
        _sut = new LoanService(Context, _fineService, _reservationService);
    }

    private async Task<Book> SeedBook(int totalCopies = 3, string isbn = "1234567890")
    {
        var book = new Book
        {
            Title = "Test Book", Author = "Test Author", ISBN = isbn,
            Year = 2020, TotalCopies = totalCopies, AvailableCopies = totalCopies, Genre = "Fiction"
        };
        Context.Books.Add(book);
        await Context.SaveChangesAsync();
        return book;
    }

    private async Task<Member> SeedMember(string email = "test@test.com")
    {
        var member = new Member { FullName = "Test Member", Email = email, MembershipDate = DateTime.UtcNow };
        Context.Members.Add(member);
        await Context.SaveChangesAsync();
        return member;
    }

    // --- BorrowBook: Happy path with Assert.Multiple ---

    [Test]
    [CancelAfter(5000)]
    public async Task BorrowBook_ValidRequest_CreatesLoanWithCorrectState()
    {
        // Happy path: borrowing should create a loan, set due date, and reduce copies
        // [CancelAfter] ensures the test completes within 5 seconds

        // Arrange
        var book = await SeedBook(totalCopies: 3);
        var member = await SeedMember();

        // Act
        var before = DateTime.UtcNow;
        var loan = await _sut.BorrowBook(member.Id, book.Id);

        // Assert
        var updatedBook = await Context.Books.FindAsync(book.Id);
        Assert.Multiple(() =>
        {
            Assert.That(loan.Id, Is.GreaterThan(0));
            Assert.That(loan.BookId, Is.EqualTo(book.Id));
            Assert.That(loan.MemberId, Is.EqualTo(member.Id));
            Assert.That(loan.ReturnDate, Is.Null);
            Assert.That(loan.DueDate.Date, Is.EqualTo(loan.LoanDate.Date.AddDays(14)));
            Assert.That(loan.LoanDate, Is.GreaterThanOrEqualTo(before));
            Assert.That(updatedBook!.AvailableCopies, Is.EqualTo(2));
        });
    }

    // --- BorrowBook: Validation errors ---

    [Test]
    public async Task BorrowBook_WithInvalidBookId_ThrowsArgumentException()
    {
        // Non-existent book should be rejected

        // Arrange
        var member = await SeedMember();

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.BorrowBook(member.Id, 999));
        Assert.That(ex!.Message, Does.Contain("Book not found"));
    }

    [Test]
    public async Task BorrowBook_WithInvalidMemberId_ThrowsArgumentException()
    {
        // Non-existent member should be rejected

        // Arrange
        var book = await SeedBook();

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.BorrowBook(999, book.Id));
        Assert.That(ex!.Message, Does.Contain("Member not found"));
    }

    [Test]
    public async Task BorrowBook_WhenNoCopiesAvailable_ThrowsInvalidOperationException()
    {
        // Cannot borrow when all copies are lent out

        // Arrange
        var book = await SeedBook(totalCopies: 1);
        var member1 = await SeedMember("m1@test.com");
        var member2 = await SeedMember("m2@test.com");
        await _sut.BorrowBook(member1.Id, book.Id);

        // Act & Assert
        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => _sut.BorrowBook(member2.Id, book.Id));
        Assert.That(ex!.Message, Does.Contain("No available copies"));
    }

    [Test]
    public async Task BorrowBook_SameBookTwice_ThrowsInvalidOperationException()
    {
        // A member cannot have two active loans for the same book

        // Arrange
        var book = await SeedBook(totalCopies: 5);
        var member = await SeedMember();
        await _sut.BorrowBook(member.Id, book.Id);

        // Act & Assert
        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => _sut.BorrowBook(member.Id, book.Id));
        Assert.That(ex!.Message, Does.Contain("already has an active loan"));
    }

    // --- BorrowBook: Edge cases ---

    [Test]
    public async Task BorrowBook_AfterReturn_CanBorrowAgain()
    {
        // Once returned, a member should be able to borrow the same book again

        // Arrange
        var book = await SeedBook();
        var member = await SeedMember();
        var loan = await _sut.BorrowBook(member.Id, book.Id);
        await _sut.ReturnBook(loan.Id);

        // Act
        var newLoan = await _sut.BorrowBook(member.Id, book.Id);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(newLoan.Id, Is.Not.EqualTo(loan.Id));
            Assert.That(newLoan.ReturnDate, Is.Null);
        });
    }

    [Test]
    [CancelAfter(5000)]
    public async Task BorrowBook_MultipleDifferentBooks_AllSucceed()
    {
        // A member should be able to borrow multiple different books at the same time

        // Arrange
        var book1 = await SeedBook(totalCopies: 1, isbn: "1234567890");
        var book2 = await SeedBook(totalCopies: 1, isbn: "1234567891");
        var book3 = await SeedBook(totalCopies: 1, isbn: "1234567892");
        var member = await SeedMember();

        // Act
        await _sut.BorrowBook(member.Id, book1.Id);
        await _sut.BorrowBook(member.Id, book2.Id);
        await _sut.BorrowBook(member.Id, book3.Id);

        // Assert
        var activeLoans = await _sut.GetActiveLoans(member.Id);
        Assert.That(activeLoans, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task BorrowBook_LastCopy_SetsAvailableCopiesZero()
    {
        // Borrowing the last available copy should bring available copies to 0

        // Arrange
        var book = await SeedBook(totalCopies: 1);
        var member = await SeedMember();

        // Act
        await _sut.BorrowBook(member.Id, book.Id);

        // Assert
        var updatedBook = await Context.Books.FindAsync(book.Id);
        Assert.That(updatedBook!.AvailableCopies, Is.EqualTo(0));
    }

    // --- ReturnBook ---

    [Test]
    [Retry(3)]
    public async Task ReturnBook_ValidLoan_SetsReturnDateAndIncrementsAvailableCopies()
    {
        // Happy path: returning should set return date and give back the copy
        // [Retry] allows re-run in case of intermittent timing issues

        // Arrange
        var book = await SeedBook(totalCopies: 1);
        var member = await SeedMember();
        var loan = await _sut.BorrowBook(member.Id, book.Id);

        // Act
        var returned = await _sut.ReturnBook(loan.Id);

        // Assert
        var updatedBook = await Context.Books.FindAsync(book.Id);
        Assert.Multiple(() =>
        {
            Assert.That(returned.ReturnDate, Is.Not.Null);
            Assert.That(returned.FineAmount, Is.EqualTo(0m));
            Assert.That(updatedBook!.AvailableCopies, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ReturnBook_WhenOverdue_CalculatesFine()
    {
        // Overdue loans should be fined at 50 RSD/day

        // Arrange
        var book = await SeedBook();
        var member = await SeedMember();
        var loan = await _sut.BorrowBook(member.Id, book.Id);
        loan.DueDate = DateTime.UtcNow.AddDays(-5);
        await Context.SaveChangesAsync();

        // Act
        var returned = await _sut.ReturnBook(loan.Id);

        // Assert
        Assert.That(returned.FineAmount, Is.GreaterThanOrEqualTo(250m));
    }

    [Test]
    public async Task ReturnBook_AlreadyReturned_ThrowsInvalidOperationException()
    {
        // Cannot return the same loan twice

        // Arrange
        var book = await SeedBook();
        var member = await SeedMember();
        var loan = await _sut.BorrowBook(member.Id, book.Id);
        await _sut.ReturnBook(loan.Id);

        // Act & Assert
        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ReturnBook(loan.Id));
        Assert.That(ex!.Message, Does.Contain("already been returned"));
    }

    [Test]
    public void ReturnBook_WithInvalidLoanId_ThrowsArgumentException()
    {
        // Non-existent loan ID should be rejected

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.ReturnBook(999));
        Assert.That(ex!.Message, Does.Contain("Loan not found"));
    }

    [Test]
    public async Task ReturnBook_TriggersFulfillNextReservation()
    {
        // When a book is returned and there is a pending reservation,
        // the next reservation in queue should be auto-fulfilled

        // Arrange
        var book = await SeedBook(totalCopies: 1);
        var member1 = await SeedMember("m1@test.com");
        var member2 = await SeedMember("m2@test.com");
        var loan = await _sut.BorrowBook(member1.Id, book.Id);
        await _reservationService.ReserveBook(member2.Id, book.Id);

        // Act
        await _sut.ReturnBook(loan.Id);

        // Assert
        var reservation = Context.Reservations
            .FirstOrDefault(r => r.MemberId == member2.Id && r.BookId == book.Id);
        var member2Loans = Context.Loans
            .Where(l => l.MemberId == member2.Id && l.BookId == book.Id).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(reservation!.Status, Is.EqualTo(Server.Models.ReservationStatus.Fulfilled));
            Assert.That(member2Loans, Has.Count.EqualTo(1));
        });
    }

    // --- GetActiveLoans / GetLoanHistory with Assert.Multiple ---

    [Test]
    public async Task GetActiveLoans_ReturnsOnlyUnreturnedLoans()
    {
        // Active loans are those without a return date; empty list when none

        // Arrange
        var memberNoLoans = await SeedMember("noloans@test.com");
        var book1 = await SeedBook(totalCopies: 1, isbn: "1234567890");
        var book2 = await SeedBook(totalCopies: 1, isbn: "1234567891");
        var member = await SeedMember();
        var loan1 = await _sut.BorrowBook(member.Id, book1.Id);
        await _sut.BorrowBook(member.Id, book2.Id);
        await _sut.ReturnBook(loan1.Id);

        // Act
        var activeLoans = await _sut.GetActiveLoans(member.Id);
        var emptyLoans = await _sut.GetActiveLoans(memberNoLoans.Id);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(activeLoans, Has.Count.EqualTo(1));
            Assert.That(activeLoans[0].BookId, Is.EqualTo(book2.Id));
            Assert.That(emptyLoans, Is.Empty);
        });
    }

    [Test]
    public async Task GetLoanHistory_ReturnsAllLoans()
    {
        // History includes both active and returned loans; empty when none

        // Arrange
        var memberNoLoans = await SeedMember("noloans@test.com");
        var book1 = await SeedBook(totalCopies: 1, isbn: "1234567890");
        var book2 = await SeedBook(totalCopies: 1, isbn: "1234567891");
        var member = await SeedMember();
        var loan1 = await _sut.BorrowBook(member.Id, book1.Id);
        await _sut.BorrowBook(member.Id, book2.Id);
        await _sut.ReturnBook(loan1.Id);

        // Act
        var history = await _sut.GetLoanHistory(member.Id);
        var emptyHistory = await _sut.GetLoanHistory(memberNoLoans.Id);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(history, Has.Count.EqualTo(2));
            Assert.That(emptyHistory, Is.Empty);
        });
    }

    // --- GetFine ---

    [Test]
    public async Task GetFine_ReturnsCorrectFineBasedOnLoanState()
    {
        // For returned loans: stored fine; for active overdue: calculated on the fly

        // Arrange
        var book1 = await SeedBook(totalCopies: 1, isbn: "1234567890");
        var book2 = await SeedBook(totalCopies: 1, isbn: "1234567891");
        var member = await SeedMember();

        var returnedLoan = await _sut.BorrowBook(member.Id, book1.Id);
        await _sut.ReturnBook(returnedLoan.Id);

        var activeLoan = await _sut.BorrowBook(member.Id, book2.Id);
        activeLoan.DueDate = DateTime.UtcNow.AddDays(-3);
        await Context.SaveChangesAsync();

        // Act
        var returnedFine = await _sut.GetFine(returnedLoan.Id);
        var activeFine = await _sut.GetFine(activeLoan.Id);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(returnedFine, Is.EqualTo(0m));
            Assert.That(activeFine, Is.GreaterThanOrEqualTo(150m));
        });
    }

    [Test]
    public async Task GetFine_ActiveLoanNotOverdue_ReturnsZero()
    {
        // An active loan that is not yet overdue should have 0 fine

        // Arrange
        var book = await SeedBook();
        var member = await SeedMember();
        var loan = await _sut.BorrowBook(member.Id, book.Id);

        // Act
        var fine = await _sut.GetFine(loan.Id);

        // Assert
        Assert.That(fine, Is.EqualTo(0m));
    }

    [Test]
    public void GetFine_WithInvalidLoanId_ThrowsArgumentException()
    {
        // Non-existent loan should throw

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.GetFine(999));
        Assert.That(ex!.Message, Does.Contain("Loan not found"));
    }

    // --- BorrowBook: Max loan limit ---

    [Test]
    public async Task BorrowBook_WhenMaxLoanLimitReached_ThrowsInvalidOperationException()
    {
        // A member cannot borrow more than 5 books at the same time

        // Arrange
        var member = await SeedMember();
        for (int i = 0; i < 5; i++)
        {
            var b = await SeedBook(totalCopies: 1, isbn: $"100000000{i}");
            await _sut.BorrowBook(member.Id, b.Id);
        }
        var extraBook = await SeedBook(totalCopies: 1, isbn: "2000000000");

        // Act & Assert
        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => _sut.BorrowBook(member.Id, extraBook.Id));
        Assert.That(ex!.Message, Does.Contain("maximum loan limit"));
    }

    // --- BorrowBook: Overdue block ---

    [Test]
    public async Task BorrowBook_WhenMemberHasOverdueBooks_ThrowsInvalidOperationException()
    {
        // A member with overdue unreturned books cannot borrow new ones

        // Arrange
        var book1 = await SeedBook(totalCopies: 1, isbn: "1234567890");
        var book2 = await SeedBook(totalCopies: 1, isbn: "1234567891");
        var member = await SeedMember();
        var loan = await _sut.BorrowBook(member.Id, book1.Id);
        loan.DueDate = DateTime.UtcNow.AddDays(-5);
        await Context.SaveChangesAsync();

        // Act & Assert
        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => _sut.BorrowBook(member.Id, book2.Id));
        Assert.That(ex!.Message, Does.Contain("overdue books"));
    }

    // --- BorrowBook: Response includes Book and Member ---

    [Test]
    public async Task BorrowBook_ValidRequest_ReturnsLoanWithBookAndMember()
    {
        // The returned loan should have populated Book and Member properties

        // Arrange
        var book = await SeedBook();
        var member = await SeedMember();

        // Act
        var loan = await _sut.BorrowBook(member.Id, book.Id);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(loan.Book, Is.Not.Null);
            Assert.That(loan.Book.Title, Is.EqualTo("Test Book"));
            Assert.That(loan.Member, Is.Not.Null);
            Assert.That(loan.Member.FullName, Is.EqualTo("Test Member"));
        });
    }
}
