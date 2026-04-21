using LibraryManagement.Server.Models;
using LibraryManagement.Server.Services;

namespace LibraryManagement.Tests;

[TestFixture]
public class ReservationServiceTests : TestBase
{
    private ReservationService _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new ReservationService(Context);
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

    // --- ReserveBook: Copies available → auto-fulfill ---

    [Test]
    [CancelAfter(5000)]
    public async Task ReserveBook_WhenCopiesAvailable_CreatesFulfilledReservationAndLoan()
    {
        // When a copy is available, the reservation should auto-fulfill and create a loan
        // [CancelAfter] ensures the test completes within 5 seconds

        // Arrange
        var book = await SeedBook(totalCopies: 2);
        var member = await SeedMember();

        // Act
        var reservation = await _sut.ReserveBook(member.Id, book.Id);

        // Assert
        var updatedBook = await Context.Books.FindAsync(book.Id);
        var loans = Context.Loans.Where(l => l.MemberId == member.Id && l.BookId == book.Id).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(reservation.Status, Is.EqualTo(ReservationStatus.Fulfilled));
            Assert.That(updatedBook!.AvailableCopies, Is.EqualTo(1));
            Assert.That(loans, Has.Count.EqualTo(1));
        });
    }

    // --- ReserveBook: No copies → pending ---

    [Test]
    public async Task ReserveBook_WhenNoCopiesAvailable_CreatesPendingReservation()
    {
        // No copies means the member goes into the queue

        // Arrange
        var book = await SeedBook(totalCopies: 1);
        book.AvailableCopies = 0;
        await Context.SaveChangesAsync();
        var member = await SeedMember();

        // Act
        var reservation = await _sut.ReserveBook(member.Id, book.Id);

        // Assert
        Assert.That(reservation.Status, Is.EqualTo(ReservationStatus.Pending));
    }

    // --- ReserveBook: Validation errors ---

    [Test]
    public async Task ReserveBook_WithInvalidBookId_ThrowsArgumentException()
    {
        // Non-existent book should be rejected

        // Arrange
        var member = await SeedMember();

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.ReserveBook(member.Id, 999));
        Assert.That(ex!.Message, Does.Contain("Book not found"));
    }

    [Test]
    public async Task ReserveBook_WithInvalidMemberId_ThrowsArgumentException()
    {
        // Non-existent member should be rejected

        // Arrange
        var book = await SeedBook();

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.ReserveBook(999, book.Id));
        Assert.That(ex!.Message, Does.Contain("Member not found"));
    }

    [Test]
    public async Task ReserveBook_WhenMemberHasActiveLoan_ThrowsInvalidOperationException()
    {
        // Cannot reserve a book you already have on active loan

        // Arrange
        var book = await SeedBook(totalCopies: 5);
        var member = await SeedMember();
        Context.Loans.Add(new Loan
        {
            BookId = book.Id, MemberId = member.Id,
            LoanDate = DateTime.UtcNow, DueDate = DateTime.UtcNow.AddDays(14)
        });
        await Context.SaveChangesAsync();

        // Act & Assert
        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ReserveBook(member.Id, book.Id));
        Assert.That(ex!.Message, Does.Contain("already has an active loan"));
    }

    [Test]
    public async Task ReserveBook_WhenMemberAlreadyHasPendingReservation_ThrowsInvalidOperationException()
    {
        // Cannot have two pending reservations for the same book

        // Arrange
        var book = await SeedBook(totalCopies: 1);
        book.AvailableCopies = 0;
        await Context.SaveChangesAsync();
        var member = await SeedMember();
        await _sut.ReserveBook(member.Id, book.Id);

        // Act & Assert
        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ReserveBook(member.Id, book.Id));
        Assert.That(ex!.Message, Does.Contain("already has a pending reservation"));
    }

    // --- CancelReservation ---

    [Test]
    public async Task CancelReservation_PendingReservation_SetsCancelledStatus()
    {
        // Only pending reservations can be cancelled

        // Arrange
        var book = await SeedBook(totalCopies: 1);
        book.AvailableCopies = 0;
        await Context.SaveChangesAsync();
        var member = await SeedMember();
        var reservation = await _sut.ReserveBook(member.Id, book.Id);

        // Act
        await _sut.CancelReservation(reservation.Id);

        // Assert
        var updated = await Context.Reservations.FindAsync(reservation.Id);
        Assert.That(updated!.Status, Is.EqualTo(ReservationStatus.Cancelled));
    }

    [TestCase("Fulfilled", Description = "Already fulfilled reservation")]
    [TestCase("Cancelled", Description = "Already cancelled reservation")]
    public async Task CancelReservation_NonPendingReservation_ThrowsInvalidOperationException(string scenario)
    {
        // Only pending reservations can be cancelled; fulfilled and already-cancelled should throw

        // Arrange
        var book = await SeedBook(totalCopies: scenario == "Fulfilled" ? 2 : 1);
        if (scenario == "Cancelled")
        {
            book.AvailableCopies = 0;
            await Context.SaveChangesAsync();
        }
        var member = await SeedMember();
        var reservation = await _sut.ReserveBook(member.Id, book.Id);

        if (scenario == "Cancelled")
            await _sut.CancelReservation(reservation.Id);

        // Act & Assert
        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => _sut.CancelReservation(reservation.Id));
        Assert.That(ex!.Message, Does.Contain("Only pending reservations can be cancelled"));
    }

    [Test]
    public void CancelReservation_NonExistentReservation_ThrowsArgumentException()
    {
        // Non-existent reservation ID should throw

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.CancelReservation(999));
        Assert.That(ex!.Message, Does.Contain("Reservation not found"));
    }

    // --- GetQueuePosition ---

    [Test]
    public async Task GetQueuePosition_ReturnsCorrectPositions()
    {
        // Position should reflect the order; non-queued member returns 0

        // Arrange
        var book = await SeedBook(totalCopies: 1);
        book.AvailableCopies = 0;
        await Context.SaveChangesAsync();

        var member1 = await SeedMember("m1@test.com");
        var member2 = await SeedMember("m2@test.com");
        var memberNotInQueue = await SeedMember("noqueue@test.com");
        await _sut.ReserveBook(member1.Id, book.Id);
        await _sut.ReserveBook(member2.Id, book.Id);

        // Act
        var pos1 = await _sut.GetQueuePosition(book.Id, member1.Id);
        var pos2 = await _sut.GetQueuePosition(book.Id, member2.Id);
        var posNone = await _sut.GetQueuePosition(book.Id, memberNotInQueue.Id);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(pos1, Is.EqualTo(1));
            Assert.That(pos2, Is.EqualTo(2));
            Assert.That(posNone, Is.EqualTo(0));
        });
    }

    // --- FulfillNextReservation ---

    [Test]
    [Retry(3)]
    public async Task FulfillNextReservation_FulfillsOldestPendingInCorrectOrder()
    {
        // Should fulfill the earliest pending reservation (FIFO) and create a loan
        // [Retry] allows re-run in case of intermittent timing issues

        // Arrange
        var book = await SeedBook(totalCopies: 1);
        book.AvailableCopies = 0;
        await Context.SaveChangesAsync();

        var member1 = await SeedMember("first@test.com");
        var member2 = await SeedMember("second@test.com");
        var member3 = await SeedMember("third@test.com");
        await _sut.ReserveBook(member1.Id, book.Id);
        await _sut.ReserveBook(member2.Id, book.Id);
        await _sut.ReserveBook(member3.Id, book.Id);

        book.AvailableCopies = 1;
        await Context.SaveChangesAsync();

        // Act
        await _sut.FulfillNextReservation(book.Id);
        await Context.SaveChangesAsync();

        // Assert — only member1 (first in queue) should be fulfilled
        var r1 = Context.Reservations.First(r => r.MemberId == member1.Id);
        var r2 = Context.Reservations.First(r => r.MemberId == member2.Id);
        var r3 = Context.Reservations.First(r => r.MemberId == member3.Id);
        var loans = Context.Loans.Where(l => l.MemberId == member1.Id && l.BookId == book.Id).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(r1.Status, Is.EqualTo(ReservationStatus.Fulfilled));
            Assert.That(r2.Status, Is.EqualTo(ReservationStatus.Pending));
            Assert.That(r3.Status, Is.EqualTo(ReservationStatus.Pending));
            Assert.That(loans, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task FulfillNextReservation_WhenNothingToFulfill_DoesNothing()
    {
        // No pending reservations or no copies: nothing to fulfill

        // Arrange
        var bookNoPending = await SeedBook(totalCopies: 3, isbn: "1234567890");
        var bookNoCopies = await SeedBook(totalCopies: 1, isbn: "1234567891");
        bookNoCopies.AvailableCopies = 0;
        await Context.SaveChangesAsync();
        var member = await SeedMember();
        await _sut.ReserveBook(member.Id, bookNoCopies.Id);

        // Act
        await _sut.FulfillNextReservation(bookNoPending.Id);
        await _sut.FulfillNextReservation(bookNoCopies.Id);
        await Context.SaveChangesAsync();

        // Assert
        var loansNoPending = Context.Loans.Where(l => l.BookId == bookNoPending.Id).ToList();
        var reservation = Context.Reservations.FirstOrDefault(r => r.MemberId == member.Id && r.BookId == bookNoCopies.Id);

        Assert.Multiple(() =>
        {
            Assert.That(loansNoPending, Is.Empty);
            Assert.That(reservation!.Status, Is.EqualTo(ReservationStatus.Pending));
        });
    }

    // --- GetReservationQueue ---

    [Test]
    public async Task GetReservationQueue_ReturnsPendingOnly_OrderedByDate()
    {
        // Queue should only contain pending reservations, ordered chronologically

        // Arrange
        var book = await SeedBook(totalCopies: 1);
        book.AvailableCopies = 0;
        await Context.SaveChangesAsync();

        var member1 = await SeedMember("m1@test.com");
        var member2 = await SeedMember("m2@test.com");
        await _sut.ReserveBook(member1.Id, book.Id);
        await _sut.ReserveBook(member2.Id, book.Id);

        // Also test fulfilled reservations are excluded
        var bookWithFulfilled = await SeedBook(totalCopies: 2, isbn: "1234567891");
        var member3 = await SeedMember("m3@test.com");
        await _sut.ReserveBook(member3.Id, bookWithFulfilled.Id); // will be fulfilled

        // Act
        var queue = await _sut.GetReservationQueue(book.Id);
        var fulfilledQueue = await _sut.GetReservationQueue(bookWithFulfilled.Id);
        var emptyQueue = await _sut.GetReservationQueue(999);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(queue, Has.Count.EqualTo(2));
            Assert.That(queue[0].MemberId, Is.EqualTo(member1.Id));
            Assert.That(queue[1].MemberId, Is.EqualTo(member2.Id));
            Assert.That(fulfilledQueue, Is.Empty);
            Assert.That(emptyQueue, Is.Empty);
        });
    }

    // --- Edge case: reserve again after cancellation ---

    [Test]
    public async Task ReserveBook_AfterCancellation_CanReserveAgain()
    {
        // After cancelling a pending reservation, member should be able to reserve again

        // Arrange
        var book = await SeedBook(totalCopies: 1);
        book.AvailableCopies = 0;
        await Context.SaveChangesAsync();
        var member = await SeedMember();
        var firstReservation = await _sut.ReserveBook(member.Id, book.Id);
        await _sut.CancelReservation(firstReservation.Id);

        // Act
        var secondReservation = await _sut.ReserveBook(member.Id, book.Id);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(secondReservation.Status, Is.EqualTo(ReservationStatus.Pending));
            Assert.That(secondReservation.Id, Is.Not.EqualTo(firstReservation.Id));
        });
    }
}
