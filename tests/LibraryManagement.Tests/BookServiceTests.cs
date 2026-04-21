using LibraryManagement.Server.Models;
using LibraryManagement.Server.Services;

namespace LibraryManagement.Tests;

[TestFixture]
public class BookServiceTests : TestBase
{
    private BookService _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new BookService(Context);
    }

    // --- Helper ---
    private Book CreateValidBook(string isbn = "1234567890") => new()
    {
        Title = "Test Book",
        Author = "Test Author",
        ISBN = isbn,
        Year = 2020,
        TotalCopies = 3,
        Genre = "Fiction"
    };

    // --- AddBook: Happy path with Assert.Multiple ---

    [Test]
    [Repeat(2)]
    public async Task AddBook_WithValidData_ReturnsBookWithIdAndCorrectCopies()
    {
        // Happy path: valid book should be persisted with correct state
        // [Repeat] ensures consistent behavior across runs

        // Arrange
        var book = CreateValidBook();
        book.AvailableCopies = 0; // caller sends 0, service should override

        // Act
        var result = await _sut.AddBook(book);

        // Assert — Assert.Multiple ensures all assertions run even if one fails
        Assert.Multiple(() =>
        {
            Assert.That(result.Id, Is.GreaterThan(0));
            Assert.That(result.Title, Is.EqualTo("Test Book"));
            Assert.That(result.AvailableCopies, Is.EqualTo(result.TotalCopies));
            Assert.That(result.AvailableCopies, Is.EqualTo(3));
        });
    }

    // --- AddBook: Title/Author validation with [Values] ---

    [Test]
    public void AddBook_WithInvalidTitle_ThrowsArgumentException(
        [Values("", "   ")] string invalidTitle)
    {
        // Both empty and whitespace-only titles should be rejected

        // Arrange
        var book = CreateValidBook();
        book.Title = invalidTitle;

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.AddBook(book));
        Assert.That(ex!.Message, Does.Contain("Title cannot be empty"));
    }

    [Test]
    public void AddBook_WithInvalidAuthor_ThrowsArgumentException(
        [Values("", "   ")] string invalidAuthor)
    {
        // Both empty and whitespace-only authors should be rejected

        // Arrange
        var book = CreateValidBook();
        book.Author = invalidAuthor;

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.AddBook(book));
        Assert.That(ex!.Message, Does.Contain("Author cannot be empty"));
    }

    // --- AddBook: Year validation ---

    [Test]
    public void AddBook_WithYearInFuture_ThrowsArgumentException()
    {
        // Cannot add a book published in the future

        // Arrange
        var book = CreateValidBook();
        book.Year = DateTime.UtcNow.Year + 1;

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.AddBook(book));
        Assert.That(ex!.Message, Does.Contain("Year must be between 1000 and the current year"));
    }

    [Test]
    public async Task AddBook_WithCurrentYear_Succeeds()
    {
        // Boundary: current year is valid

        // Arrange
        var book = CreateValidBook();
        book.Year = DateTime.UtcNow.Year;

        // Act
        var result = await _sut.AddBook(book);

        // Assert
        Assert.That(result.Year, Is.EqualTo(DateTime.UtcNow.Year));
    }

    // --- AddBook: TotalCopies validation with [Range] ---

    [Test]
    public void AddBook_WithInvalidTotalCopies_ThrowsArgumentException(
        [Range(-2, 0)] int invalidCopies)
    {
        // TotalCopies must be > 0; test with -2, -1, 0

        // Arrange
        var book = CreateValidBook();
        book.TotalCopies = invalidCopies;

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.AddBook(book));
        Assert.That(ex!.Message, Does.Contain("TotalCopies must be greater than 0"));
    }

    // --- AddBook: ISBN validation with [TestCase] ---

    [TestCase("12345", Description = "Too short")]
    [TestCase("123456789X", Description = "Contains letters")]
    [TestCase("", Description = "Empty string")]
    public void AddBook_WithInvalidIsbn_ThrowsArgumentException(string invalidIsbn)
    {
        // ISBN must be exactly 10 or 13 digits

        // Arrange
        var book = CreateValidBook(isbn: invalidIsbn);

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.AddBook(book));
        Assert.That(ex!.Message, Does.Contain("Invalid ISBN format"));
    }

    [TestCase("9781234567890", Description = "13-digit ISBN")]
    [TestCase("978-3-16-148410-0", Description = "ISBN with dashes")]
    [TestCase("978 3 16 148410 0", Description = "ISBN with spaces")]
    public async Task AddBook_WithValidIsbnFormats_Succeeds(string isbn)
    {
        // Various valid ISBN formats should all be accepted

        // Arrange
        var book = CreateValidBook(isbn: isbn);

        // Act
        var result = await _sut.AddBook(book);

        // Assert
        Assert.That(result.Id, Is.GreaterThan(0));
    }

    // --- GetAllBooks / GetAvailableBooks with Assert.Multiple ---

    [Test]
    public async Task GetAllBooks_ReturnsCorrectCounts()
    {
        // Covers both empty and populated database scenarios

        // Arrange — initially empty
        var emptyResult = await _sut.GetAllBooks();

        await _sut.AddBook(CreateValidBook("1234567890"));
        await _sut.AddBook(CreateValidBook("1234567891"));

        // Act
        var result = await _sut.GetAllBooks();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(emptyResult, Is.Empty);
            Assert.That(result, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public async Task GetAvailableBooks_OnlyReturnsWithCopiesAboveZero()
    {
        // Books with 0 available copies should be filtered out

        // Arrange
        var book1 = await _sut.AddBook(CreateValidBook("1234567890"));
        var book2 = await _sut.AddBook(CreateValidBook("1234567891"));
        book2.AvailableCopies = 0;
        await Context.SaveChangesAsync();

        // Act
        var result = await _sut.GetAvailableBooks();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].Id, Is.EqualTo(book1.Id));
        });
    }

    // --- Search with Assert.Multiple ---

    [Test]
    public async Task SearchByTitle_FindsMatchingBooks_CaseInsensitive()
    {
        // Search should be case-insensitive substring match

        // Arrange
        await _sut.AddBook(new Book { Title = "The Great Gatsby", Author = "F. Scott", ISBN = "1234567890", Year = 1925, TotalCopies = 1 });
        await _sut.AddBook(new Book { Title = "Great Expectations", Author = "Dickens", ISBN = "1234567891", Year = 1861, TotalCopies = 1 });
        await _sut.AddBook(new Book { Title = "1984", Author = "Orwell", ISBN = "1234567892", Year = 1949, TotalCopies = 1 });

        // Act
        var lowerResult = await _sut.SearchByTitle("great");
        var upperResult = await _sut.SearchByTitle("GATSBY");
        var emptyResult = await _sut.SearchByTitle("");
        var noMatchResult = await _sut.SearchByTitle("NonExistentTitle");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(lowerResult, Has.Count.EqualTo(2));
            Assert.That(upperResult, Has.Count.EqualTo(1));
            Assert.That(emptyResult, Is.Empty);
            Assert.That(noMatchResult, Is.Empty);
        });
    }

    [Test]
    public async Task SearchByAuthor_FindsMatchingBooks_CaseInsensitive()
    {
        // Author search should also be case-insensitive

        // Arrange
        await _sut.AddBook(new Book { Title = "Book1", Author = "John Smith", ISBN = "1234567890", Year = 2000, TotalCopies = 1 });
        await _sut.AddBook(new Book { Title = "Book2", Author = "Jane Doe", ISBN = "1234567891", Year = 2000, TotalCopies = 1 });

        // Act
        var result = await _sut.SearchByAuthor("john");
        var emptyResult = await _sut.SearchByAuthor("");
        var noMatchResult = await _sut.SearchByAuthor("NonExistentAuthor");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].Author, Is.EqualTo("John Smith"));
            Assert.That(emptyResult, Is.Empty);
            Assert.That(noMatchResult, Is.Empty);
        });
    }

    // --- GetBookById ---

    [Test]
    public async Task GetBookById_WithValidId_ReturnsBook()
    {
        // Should retrieve the exact book by its ID

        // Arrange
        var book = await _sut.AddBook(CreateValidBook());

        // Act
        var result = await _sut.GetBookById(book.Id);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.Not.Null);
            Assert.That(result!.Title, Is.EqualTo("Test Book"));
        });
    }

    [Test]
    public async Task GetBookById_WithInvalidId_ReturnsNull()
    {
        // Non-existent ID returns null, not an exception

        // Act
        var result = await _sut.GetBookById(999);

        // Assert
        Assert.That(result, Is.Null);
    }

    // --- UpdateBook: Happy path with Assert.Multiple ---

    [Test]
    public async Task UpdateBook_WithValidData_UpdatesAllFields()
    {
        // Happy path: updating title, author, year, genre should persist; ISBN stays unchanged

        // Arrange
        var book = await _sut.AddBook(CreateValidBook("1234567890"));

        // Act
        var result = await _sut.UpdateBook(book.Id, new Book
        {
            Title = "Updated Title",
            Author = "Updated Author",
            ISBN = "9999999999",
            Year = 2022,
            Genre = "Sci-Fi",
            TotalCopies = 3
        });

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.Title, Is.EqualTo("Updated Title"));
            Assert.That(result.Author, Is.EqualTo("Updated Author"));
            Assert.That(result.Year, Is.EqualTo(2022));
            Assert.That(result.Genre, Is.EqualTo("Sci-Fi"));
            Assert.That(result.ISBN, Is.EqualTo("9999999999")); // ISBN now updated
        });
    }

    // --- UpdateBook: Validation with [Values] ---

    [Test]
    public async Task UpdateBook_WithInvalidTitle_ThrowsArgumentException(
        [Values("", "   ")] string invalidTitle)
    {
        // Title validation should apply on update too

        // Arrange
        var book = await _sut.AddBook(CreateValidBook());

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.UpdateBook(book.Id, new Book
        {
            Title = invalidTitle, Author = "Author", ISBN = book.ISBN, Year = 2020, TotalCopies = 1
        }));
        Assert.That(ex!.Message, Does.Contain("Title cannot be empty"));
    }

    [Test]
    public async Task UpdateBook_WithInvalidAuthor_ThrowsArgumentException(
        [Values("", "   ")] string invalidAuthor)
    {
        // Author validation should apply on update too

        // Arrange
        var book = await _sut.AddBook(CreateValidBook());

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.UpdateBook(book.Id, new Book
        {
            Title = "Title", Author = invalidAuthor, ISBN = book.ISBN, Year = 2020, TotalCopies = 1
        }));
        Assert.That(ex!.Message, Does.Contain("Author cannot be empty"));
    }

    [Test]
    public void UpdateBook_WithInvalidId_ThrowsKeyNotFoundException()
    {
        // Non-existent book ID should throw KeyNotFoundException

        // Act & Assert
        Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.UpdateBook(999, new Book
        {
            Title = "X", Author = "X", ISBN = "1234567890", Year = 2020, TotalCopies = 1
        }));
    }

    [Test]
    public async Task UpdateBook_WithFutureYear_ThrowsArgumentException()
    {
        // Year validation should apply on update too

        // Arrange
        var book = await _sut.AddBook(CreateValidBook());

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.UpdateBook(book.Id, new Book
        {
            Title = "Title", Author = "Author", ISBN = book.ISBN, Year = DateTime.UtcNow.Year + 1, TotalCopies = 1
        }));
        Assert.That(ex!.Message, Does.Contain("Year must be between 1000 and the current year"));
    }

    [Test]
    public async Task UpdateBook_WithZeroTotalCopies_ThrowsArgumentException()
    {
        // Must have at least 1 copy

        // Arrange
        var book = await _sut.AddBook(CreateValidBook());

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.UpdateBook(book.Id, new Book
        {
            Title = "Title", Author = "Author", ISBN = book.ISBN, Year = 2020, TotalCopies = 0
        }));
        Assert.That(ex!.Message, Does.Contain("TotalCopies must be greater than 0"));
    }

    // --- UpdateBook: TotalCopies / AvailableCopies logic ---

    [TestCase(5, 5, 3, Description = "Increase from 3 to 5, no loans")]
    [TestCase(2, 2, 3, Description = "Decrease from 3 to 2, no loans")]
    [TestCase(1, 1, 3, Description = "Decrease from 3 to 1, no loans")]
    [TestCase(4, 2, 1, Description = "Increase from 3 to 4, 2 loaned out (available=1 -> 2)")]
    [TestCase(5, 3, 1, Description = "Increase from 3 to 5, 2 loaned out (available=1 -> 3)")]
    public async Task UpdateBook_ChangeTotalCopies_AdjustsAvailableCopies(
        int newTotalCopies, int expectedAvailable, int startingAvailable)
    {
        // Changing TotalCopies should adjust AvailableCopies proportionally

        // Arrange
        var book = await _sut.AddBook(CreateValidBook()); // Total=3, Available=3
        book.AvailableCopies = startingAvailable;
        await Context.SaveChangesAsync();

        // Act
        var result = await _sut.UpdateBook(book.Id, new Book
        {
            Title = book.Title, Author = book.Author, ISBN = book.ISBN,
            Year = book.Year, Genre = book.Genre, TotalCopies = newTotalCopies
        });

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.TotalCopies, Is.EqualTo(newTotalCopies));
            Assert.That(result.AvailableCopies, Is.EqualTo(expectedAvailable));
        });
    }

    [Test]
    public async Task UpdateBook_CannotReduceBelowLoanedCopies_ThrowsArgumentException()
    {
        // If 2 copies are loaned out, cannot reduce TotalCopies to 1

        // Arrange
        var book = await _sut.AddBook(CreateValidBook()); // Total=3, Available=3
        book.AvailableCopies = 1; // simulate 2 copies loaned out
        await Context.SaveChangesAsync();

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.UpdateBook(book.Id, new Book
        {
            Title = book.Title, Author = book.Author, ISBN = book.ISBN,
            Year = book.Year, Genre = book.Genre, TotalCopies = 1
        }));
        Assert.That(ex!.Message, Does.Contain("Cannot reduce TotalCopies below the number of currently loaned copies"));
    }

    // --- Ignored test example ---

    [Test]
    public async Task UpdateBook_WithDuplicateIsbn_ThrowsArgumentException()
    {
        // Updating a book's ISBN to one that already exists should be rejected

        // Arrange
        await _sut.AddBook(CreateValidBook("1234567890"));
        var book2 = await _sut.AddBook(CreateValidBook("1234567891"));

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.UpdateBook(book2.Id, new Book
        {
            Title = "X", Author = "X", ISBN = "1234567890", Year = 2020, TotalCopies = 1
        }));
        Assert.That(ex!.Message, Does.Contain("A book with this ISBN already exists"));
    }
}
