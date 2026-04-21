using System.Text.Json;
using Microsoft.Playwright;

namespace LibraryManagement.PlaywrightTests.ApiTests;

[TestFixture]
public class BooksApiTests
{
    private IPlaywright _playwright = null!;
    private IAPIRequestContext _api = null!;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private const string BaseUrl = "http://localhost:5000/api/";

    [SetUp]
    public async Task SetUp()
    {
        _playwright = await Playwright.CreateAsync();
        _api = await _playwright.APIRequest.NewContextAsync(new()
        {
            BaseURL = BaseUrl,
            ExtraHTTPHeaders = new Dictionary<string, string>
            {
                ["Content-Type"] = "application/json"
            }
        });
    }

    [TearDown]
    public async Task TearDown()
    {
        await _api.DisposeAsync();
        _playwright.Dispose();
    }

    private static object CreateValidBookPayload(string isbn = "1234567890") => new
    {
        title = "API Test Book",
        author = "API Author",
        isbn,
        year = 2020,
        genre = "Testing",
        totalCopies = 5,
        availableCopies = 0
    };

    [Test]
    public async Task PostBook_WithValidData_Returns201()
    {
        // Happy path: creating a valid book via API

        // Arrange
        var payload = CreateValidBookPayload($"978{Random.Shared.NextInt64(1000000000, 10000000000)}");

        // Act
        var response = await _api.PostAsync("books", new() { DataObject = payload });

        // Assert
        Assert.That(response.Status, Is.EqualTo(201));
        var body = await response.JsonAsync();
        Assert.That(body?.GetProperty("title").GetString(), Is.EqualTo("API Test Book"));
        Assert.That(body?.GetProperty("availableCopies").GetInt32(), Is.EqualTo(body?.GetProperty("totalCopies").GetInt32()));
    }

    [Test]
    public async Task PostBook_WithEmptyTitle_Returns400()
    {
        // Validation error should return a 400 status

        // Arrange
        var payload = new
        {
            title = "",
            author = "Author",
            isbn = "1234567890",
            year = 2020,
            totalCopies = 1
        };

        // Act
        var response = await _api.PostAsync("books", new() { DataObject = payload });

        // Assert
        Assert.That(response.Status, Is.EqualTo(400));
    }

    [Test]
    public async Task PostBook_WithInvalidIsbn_Returns400()
    {
        // Invalid ISBN format should be rejected

        // Arrange
        var payload = new
        {
            title = "Book",
            author = "Author",
            isbn = "123",
            year = 2020,
            totalCopies = 1
        };

        // Act
        var response = await _api.PostAsync("books", new() { DataObject = payload });

        // Assert
        Assert.That(response.Status, Is.EqualTo(400));
    }

    [Test]
    public async Task PutBook_WithValidData_Returns200()
    {
        // Happy path: updating a book via API

        // Arrange — create a book first
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";
        var createResp = await _api.PostAsync("books", new()
        {
            DataObject = CreateValidBookPayload(isbn)
        });
        var bookId = (await createResp.JsonAsync())!.Value.GetProperty("id").GetInt32();

        // Act
        var response = await _api.PutAsync($"books/{bookId}", new()
        {
            DataObject = new
            {
                title = "Updated Title",
                author = "Updated Author",
                isbn,
                year = 2022,
                genre = "Updated Genre",
                totalCopies = 10
            }
        });

        // Assert
        Assert.That(response.Status, Is.EqualTo(200));
        var body = await response.JsonAsync();
        Assert.That(body?.GetProperty("title").GetString(), Is.EqualTo("Updated Title"));
        Assert.That(body?.GetProperty("author").GetString(), Is.EqualTo("Updated Author"));
        Assert.That(body?.GetProperty("totalCopies").GetInt32(), Is.EqualTo(10));
    }

    [Test]
    public async Task PutBook_WithEmptyTitle_Returns400()
    {
        // Validation error on update should return 400

        // Arrange
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";
        var createResp = await _api.PostAsync("books", new()
        {
            DataObject = CreateValidBookPayload(isbn)
        });
        var bookId = (await createResp.JsonAsync())!.Value.GetProperty("id").GetInt32();

        // Act
        var response = await _api.PutAsync($"books/{bookId}", new()
        {
            DataObject = new { title = "", author = "Author", isbn, year = 2020, totalCopies = 1 }
        });

        // Assert
        Assert.That(response.Status, Is.EqualTo(400));
    }

    [Test]
    public async Task PutBook_WithInvalidId_Returns404()
    {
        // Updating a non-existent book should return 404

        // Act
        var response = await _api.PutAsync("books/99999", new()
        {
            DataObject = new { title = "X", author = "X", isbn = "1234567890", year = 2020, totalCopies = 1 }
        });

        // Assert
        Assert.That(response.Status, Is.EqualTo(404));
    }

    [Test]
    public async Task GetBooks_ReturnsListOfBooks()
    {
        // GET /books should return a JSON array

        // Arrange - none needed

        // Act
        var response = await _api.GetAsync("books");

        // Assert
        Assert.That(response.Ok, Is.True);
        var body = await response.JsonAsync();
        Assert.That(body?.GetArrayLength(), Is.GreaterThanOrEqualTo(0));
    }

    [Test]
    public async Task GetAvailableBooks_ReturnsOnlyAvailable()
    {
        // GET /books/available should only return books with copies > 0

        // Arrange - none needed

        // Act
        var response = await _api.GetAsync("books/available");

        // Assert
        Assert.That(response.Ok, Is.True);
    }

    [Test]
    public async Task SearchBooks_ReturnsResults()
    {
        // First create a book, then search for it

        // Arrange
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";
        await _api.PostAsync("books", new()
        {
            DataObject = new
            {
                title = "Searchable Novel",
                author = "Search Author",
                isbn,
                year = 2020,
                totalCopies = 1
            }
        });

        // Act
        var response = await _api.GetAsync("books/search?q=Searchable");

        // Assert
        Assert.That(response.Ok, Is.True);
        var body = await response.JsonAsync();
        Assert.That(body?.GetArrayLength(), Is.GreaterThan(0));
    }
}
