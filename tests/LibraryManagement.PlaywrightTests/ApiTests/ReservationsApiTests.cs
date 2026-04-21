using Microsoft.Playwright;

namespace LibraryManagement.PlaywrightTests.ApiTests;

[TestFixture]
public class ReservationsApiTests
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

    private async Task<(int BookId, int MemberId)> CreateBookAndMember(int totalCopies = 5)
    {
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";
        var bookResponse = await _api.PostAsync("books", new()
        {
            DataObject = new
            {
                title = "Reservation Book",
                author = "Author",
                isbn,
                year = 2020,
                totalCopies
            }
        });
        var bookBody = await bookResponse.JsonAsync();
        var bookId = bookBody!.Value.GetProperty("id").GetInt32();

        var memberResponse = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "Reservation Member",
                email = $"res_{Guid.NewGuid():N}@test.com"
            }
        });
        var memberBody = await memberResponse.JsonAsync();
        var memberId = memberBody!.Value.GetProperty("id").GetInt32();

        return (bookId, memberId);
    }

    [Test]
    public async Task ReserveBook_WhenAvailable_ReturnsFulfilledStatus()
    {
        // When copies are available, reservation auto-fulfills

        // Arrange
        var (bookId, memberId) = await CreateBookAndMember(totalCopies: 3);

        // Act
        var response = await _api.PostAsync("reservations", new()
        {
            DataObject = new { memberId, bookId }
        });

        // Assert
        Assert.That(response.Ok, Is.True);
        var body = await response.JsonAsync();
        // Status 1 = Fulfilled
        Assert.That(body?.GetProperty("status").GetInt32(), Is.EqualTo(1));
    }

    [Test]
    public async Task ReserveBook_WhenNoCopies_ReturnsPendingStatus()
    {
        // When no copies are available, reservation goes to pending

        // Arrange
        var (bookId, memberId1) = await CreateBookAndMember(totalCopies: 1);

        // Borrow the only copy
        await _api.PostAsync("loans/borrow", new()
        {
            DataObject = new { memberId = memberId1, bookId }
        });

        // New member to reserve
        var m2Response = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "Waiter",
                email = $"waiter_{Guid.NewGuid():N}@test.com"
            }
        });
        var m2Id = (await m2Response.JsonAsync())!.Value.GetProperty("id").GetInt32();

        // Act
        var response = await _api.PostAsync("reservations", new()
        {
            DataObject = new { memberId = m2Id, bookId }
        });

        // Assert
        Assert.That(response.Ok, Is.True);
        var body = await response.JsonAsync();
        // Status 0 = Pending
        Assert.That(body?.GetProperty("status").GetInt32(), Is.EqualTo(0));
    }

    [Test]
    public async Task CancelReservation_PendingReservation_Returns204()
    {
        // Cancelling a pending reservation should succeed

        // Arrange
        var (bookId, memberId1) = await CreateBookAndMember(totalCopies: 1);
        await _api.PostAsync("loans/borrow", new()
        {
            DataObject = new { memberId = memberId1, bookId }
        });

        var m2Response = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "Cancel Member",
                email = $"cancel_{Guid.NewGuid():N}@test.com"
            }
        });
        var m2Id = (await m2Response.JsonAsync())!.Value.GetProperty("id").GetInt32();

        var reserveResponse = await _api.PostAsync("reservations", new()
        {
            DataObject = new { memberId = m2Id, bookId }
        });
        var resBody = await reserveResponse.JsonAsync();
        var reservationId = resBody!.Value.GetProperty("id").GetInt32();

        // Act
        var response = await _api.DeleteAsync($"reservations/{reservationId}");

        // Assert
        Assert.That(response.Status, Is.EqualTo(204));
    }

    [Test]
    public async Task CancelReservation_NonExistent_Returns404()
    {
        // Cancelling a non-existent reservation should fail with 404

        // Arrange - none

        // Act
        var response = await _api.DeleteAsync("reservations/99999");

        // Assert
        Assert.That(response.Status, Is.EqualTo(404));
    }

    [Test]
    public async Task GetReservationQueue_ReturnsQueue()
    {
        // Queue endpoint should return an array

        // Arrange
        var (bookId, _) = await CreateBookAndMember();

        // Act
        var response = await _api.GetAsync($"reservations/queue/{bookId}");

        // Assert
        Assert.That(response.Ok, Is.True);
        var body = await response.JsonAsync();
        Assert.That(body?.GetArrayLength(), Is.GreaterThanOrEqualTo(0));
    }

    [Test]
    public async Task ReserveBook_InvalidBookId_Returns400()
    {
        // Reserving a non-existent book should fail

        // Arrange
        var memberResponse = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "Test",
                email = $"t_{Guid.NewGuid():N}@test.com"
            }
        });
        var memberId = (await memberResponse.JsonAsync())!.Value.GetProperty("id").GetInt32();

        // Act
        var response = await _api.PostAsync("reservations", new()
        {
            DataObject = new { memberId, bookId = 99999 }
        });

        // Assert
        Assert.That(response.Status, Is.EqualTo(400));
    }
}
