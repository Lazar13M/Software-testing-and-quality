using Microsoft.Playwright;

namespace LibraryManagement.PlaywrightTests.ApiTests;

[TestFixture]
public class LoansApiTests
{
    private IPlaywright _playwright = null!;
    private IAPIRequestContext _api = null!;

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

    private async Task<(int BookId, int MemberId)> CreateBookAndMember()
    {
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";
        var bookResponse = await _api.PostAsync("books", new()
        {
            DataObject = new
            {
                title = "Loan Test Book",
                author = "Author",
                isbn,
                year = 2020,
                totalCopies = 5
            }
        });
        var bookBody = await bookResponse.JsonAsync();
        var bookId = bookBody!.Value.GetProperty("id").GetInt32();

        var memberResponse = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "Loan Member",
                email = $"loan_{Guid.NewGuid():N}@test.com"
            }
        });
        var memberBody = await memberResponse.JsonAsync();
        var memberId = memberBody!.Value.GetProperty("id").GetInt32();

        return (bookId, memberId);
    }

    [Test]
    public async Task BorrowAndReturn_FullWorkflow_Succeeds()
    {
        // End-to-end loan lifecycle: create book, member, borrow, return

        // Arrange
        var (bookId, memberId) = await CreateBookAndMember();

        // Act - Borrow
        var borrowResponse = await _api.PostAsync("loans/borrow", new()
        {
            DataObject = new { memberId, bookId }
        });

        // Assert - Borrow
        Assert.That(borrowResponse.Ok, Is.True);
        var borrowBody = await borrowResponse.JsonAsync();
        var loanId = borrowBody!.Value.GetProperty("id").GetInt32();
        Assert.That(loanId, Is.GreaterThan(0));

        // Act - Get active loans
        var activeResponse = await _api.GetAsync($"loans/active/{memberId}");
        Assert.That(activeResponse.Ok, Is.True);
        var activeBody = await activeResponse.JsonAsync();
        Assert.That(activeBody?.GetArrayLength(), Is.GreaterThan(0));

        // Act - Check fine
        var fineResponse = await _api.GetAsync($"loans/{loanId}/fine");
        Assert.That(fineResponse.Ok, Is.True);

        // Act - Return
        var returnResponse = await _api.PostAsync($"loans/return/{loanId}");
        Assert.That(returnResponse.Ok, Is.True);
        var returnBody = await returnResponse.JsonAsync();
        Assert.That(returnBody?.GetProperty("returnDate").GetString(), Is.Not.Null);

        // Act - Verify history
        var historyResponse = await _api.GetAsync($"loans/history/{memberId}");
        Assert.That(historyResponse.Ok, Is.True);
    }

    [Test]
    public async Task Borrow_WithInvalidBookId_Returns400()
    {
        // Borrowing a non-existent book should fail

        // Arrange
        var memberResponse = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "Test",
                email = $"t_{Guid.NewGuid():N}@test.com"
            }
        });
        var memberBody = await memberResponse.JsonAsync();
        var memberId = memberBody!.Value.GetProperty("id").GetInt32();

        // Act
        var response = await _api.PostAsync("loans/borrow", new()
        {
            DataObject = new { memberId, bookId = 99999 }
        });

        // Assert
        Assert.That(response.Status, Is.EqualTo(400));
    }

    [Test]
    public async Task Borrow_WhenNoCopies_Returns409()
    {
        // Borrowing when no copies are available should return 409 Conflict

        // Arrange
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";
        var bookResponse = await _api.PostAsync("books", new()
        {
            DataObject = new
            {
                title = "One Copy Book",
                author = "Author",
                isbn,
                year = 2020,
                totalCopies = 1
            }
        });
        var bookBody = await bookResponse.JsonAsync();
        var bookId = bookBody!.Value.GetProperty("id").GetInt32();

        // Create two members
        var m1Response = await _api.PostAsync("members", new()
        {
            DataObject = new { fullName = "M1", email = $"m1_{Guid.NewGuid():N}@test.com" }
        });
        var m1Id = (await m1Response.JsonAsync())!.Value.GetProperty("id").GetInt32();

        var m2Response = await _api.PostAsync("members", new()
        {
            DataObject = new { fullName = "M2", email = $"m2_{Guid.NewGuid():N}@test.com" }
        });
        var m2Id = (await m2Response.JsonAsync())!.Value.GetProperty("id").GetInt32();

        // First borrow succeeds
        await _api.PostAsync("loans/borrow", new()
        {
            DataObject = new { memberId = m1Id, bookId }
        });

        // Act - Second borrow should fail
        var response = await _api.PostAsync("loans/borrow", new()
        {
            DataObject = new { memberId = m2Id, bookId }
        });

        // Assert
        Assert.That(response.Status, Is.EqualTo(409));
    }

    [Test]
    public async Task Return_AlreadyReturned_Returns409()
    {
        // Double return should fail with 409

        // Arrange
        var (bookId, memberId) = await CreateBookAndMember();
        var borrowResponse = await _api.PostAsync("loans/borrow", new()
        {
            DataObject = new { memberId, bookId }
        });
        var loanId = (await borrowResponse.JsonAsync())!.Value.GetProperty("id").GetInt32();
        await _api.PostAsync($"loans/return/{loanId}");

        // Act
        var response = await _api.PostAsync($"loans/return/{loanId}");

        // Assert
        Assert.That(response.Status, Is.EqualTo(409));
    }

    [Test]
    public async Task Return_InvalidLoanId_Returns404()
    {
        // Returning a non-existent loan should fail with 404

        // Arrange - none

        // Act
        var response = await _api.PostAsync("loans/return/99999");

        // Assert
        Assert.That(response.Status, Is.EqualTo(404));
    }
}
