using Microsoft.Playwright;

namespace LibraryManagement.PlaywrightTests.E2ETests;

[TestFixture]
public class ReservationsE2ETests
{
    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;
    private IPage _page = null!;
    private IAPIRequestContext _api = null!;

    private const string AppUrl = "http://localhost:5000";
    private const string ApiBase = "http://localhost:5000/api/";

    [SetUp]
    public async Task SetUp()
    {
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new() { Headless = false, SlowMo = 1000 });
        _page = await _browser.NewPageAsync(new() { ViewportSize = new ViewportSize { Width = 1280, Height = 720 } });
        _api = await _playwright.APIRequest.NewContextAsync(new()
        {
            BaseURL = ApiBase,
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
        await _page.CloseAsync();
        await _browser.CloseAsync();
        _playwright.Dispose();
    }

    [Test]
    public async Task ReserveBook_WhenAvailable_ShowsBorrowedDirectlyToast()
    {
        // When a copy is available, the UI should show "borrowed directly"

        // Arrange — seed data via API
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";
        var bookResp = await _api.PostAsync("books", new()
        {
            DataObject = new
            {
                title = "E2E Reserve Book",
                author = "Author",
                isbn,
                year = 2020,
                totalCopies = 3
            }
        });
        var bookId = (await bookResp.JsonAsync())!.Value.GetProperty("id").GetInt32();

        var memResp = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "E2E Reserve Member",
                email = $"e2e_res_{Guid.NewGuid():N}@test.com"
            }
        });
        var memberId = (await memResp.JsonAsync())!.Value.GetProperty("id").GetInt32();

        await _page.GotoAsync(AppUrl);

        // Navigate to Reservations using GetByRole
        await _page.GetByRole(AriaRole.Button, new() { Name = "Reservations" }).ClickAsync();

        // Act — open reserve modal and select from dropdowns
        await _page.GetByRole(AriaRole.Button, new() { Name = "+ Reserve Book" }).ClickAsync();
        await _page.GetByLabel("Member").SelectOptionAsync(new SelectOptionValue { Value = memberId.ToString() });
        await _page.GetByLabel("Book").SelectOptionAsync(new SelectOptionValue { Value = bookId.ToString() });
        await _page.GetByRole(AriaRole.Button, new() { Name = "Reserve", Exact = true }).ClickAsync();
        await Assertions.Expect(_page.Locator("#modal")).ToBeHiddenAsync(new() { Timeout = 5000 });

        // Assert — toast should indicate direct borrow
        var toast = _page.Locator("#toast");
        await Assertions.Expect(toast).ToContainTextAsync("borrowed directly");
    }

    [Test]
    public async Task ReserveBook_WhenNoCopies_ShowsAddedToQueueToast()
    {
        // When no copies are available, the UI should show "added to queue"

        // Arrange
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";
        var bookResp = await _api.PostAsync("books", new()
        {
            DataObject = new
            {
                title = "E2E Queue Book",
                author = "Author",
                isbn,
                year = 2020,
                totalCopies = 1
            }
        });
        var bookId = (await bookResp.JsonAsync())!.Value.GetProperty("id").GetInt32();

        // Create first member and borrow the only copy
        var m1Resp = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "Borrower",
                email = $"borrower_{Guid.NewGuid():N}@test.com"
            }
        });
        var m1Id = (await m1Resp.JsonAsync())!.Value.GetProperty("id").GetInt32();
        await _api.PostAsync("loans/borrow", new()
        {
            DataObject = new { memberId = m1Id, bookId }
        });

        // Create second member for reservation
        var m2Resp = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "Waiter",
                email = $"waiter_{Guid.NewGuid():N}@test.com"
            }
        });
        var m2Id = (await m2Resp.JsonAsync())!.Value.GetProperty("id").GetInt32();

        await _page.GotoAsync(AppUrl);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Reservations" }).ClickAsync();

        // Act
        await _page.GetByRole(AriaRole.Button, new() { Name = "+ Reserve Book" }).ClickAsync();
        await _page.GetByLabel("Member").SelectOptionAsync(new SelectOptionValue { Value = m2Id.ToString() });
        await _page.GetByLabel("Book").SelectOptionAsync(new SelectOptionValue { Value = bookId.ToString() });
        await _page.GetByRole(AriaRole.Button, new() { Name = "Reserve", Exact = true }).ClickAsync();
        await Assertions.Expect(_page.Locator("#modal")).ToBeHiddenAsync(new() { Timeout = 5000 });

        // Assert — toast should indicate queue placement
        var toast = _page.Locator("#toast");
        await Assertions.Expect(toast).ToContainTextAsync("added to queue");
    }

    [Test]
    public async Task ViewQueue_ShowsPendingReservations()
    {
        // The reservation queue should show pending reservations for a book

        // Arrange
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";
        var bookResp = await _api.PostAsync("books", new()
        {
            DataObject = new
            {
                title = "E2E Queue View Book",
                author = "Author",
                isbn,
                year = 2020,
                totalCopies = 1
            }
        });
        var bookId = (await bookResp.JsonAsync())!.Value.GetProperty("id").GetInt32();

        // Borrow the only copy
        var m1Resp = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "Holder",
                email = $"holder_{Guid.NewGuid():N}@test.com"
            }
        });
        var m1Id = (await m1Resp.JsonAsync())!.Value.GetProperty("id").GetInt32();
        await _api.PostAsync("loans/borrow", new()
        {
            DataObject = new { memberId = m1Id, bookId }
        });

        // Create a pending reservation
        var m2Resp = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "Queue Member",
                email = $"queue_{Guid.NewGuid():N}@test.com"
            }
        });
        var m2Id = (await m2Resp.JsonAsync())!.Value.GetProperty("id").GetInt32();
        await _api.PostAsync("reservations", new()
        {
            DataObject = new { memberId = m2Id, bookId }
        });

        await _page.GotoAsync(AppUrl);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Reservations" }).ClickAsync();

        // Act — select book from dropdown and view queue
        await _page.Locator("#reservation-book-select").SelectOptionAsync(new SelectOptionValue { Value = bookId.ToString() });
        await _page.GetByRole(AriaRole.Button, new() { Name = "View Queue" }).ClickAsync();

        // Assert — queue should show the member and their position using GetByText
        var resList = _page.Locator("#reservations-list");
        await Assertions.Expect(resList).ToContainTextAsync("Queue Member");
        await Assertions.Expect(resList).ToContainTextAsync("Position #1");
    }

    [Test]
    public async Task CancelReservation_ThroughUI_RemovesFromQueue()
    {
        // Cancelling a reservation through the UI Cancel button should remove it

        // Arrange
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";
        var bookResp = await _api.PostAsync("books", new()
        {
            DataObject = new
            {
                title = "E2E Cancel Book",
                author = "Author",
                isbn,
                year = 2020,
                totalCopies = 1
            }
        });
        var bookId = (await bookResp.JsonAsync())!.Value.GetProperty("id").GetInt32();

        var m1Resp = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "Holder2",
                email = $"holder2_{Guid.NewGuid():N}@test.com"
            }
        });
        var m1Id = (await m1Resp.JsonAsync())!.Value.GetProperty("id").GetInt32();
        await _api.PostAsync("loans/borrow", new()
        {
            DataObject = new { memberId = m1Id, bookId }
        });

        var m2Resp = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "Canceller",
                email = $"canceller_{Guid.NewGuid():N}@test.com"
            }
        });
        var m2Id = (await m2Resp.JsonAsync())!.Value.GetProperty("id").GetInt32();
        await _api.PostAsync("reservations", new()
        {
            DataObject = new { memberId = m2Id, bookId }
        });

        await _page.GotoAsync(AppUrl);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Reservations" }).ClickAsync();

        // View the queue first
        await _page.Locator("#reservation-book-select").SelectOptionAsync(new SelectOptionValue { Value = bookId.ToString() });
        await _page.GetByRole(AriaRole.Button, new() { Name = "View Queue" }).ClickAsync();

        // Wait for queue to load, then cancel using GetByRole
        await Assertions.Expect(_page.Locator("#reservations-list")).ToContainTextAsync("Canceller");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();

        // Assert — toast confirms cancellation
        var toast = _page.Locator("#toast");
        await Assertions.Expect(toast).ToContainTextAsync("Reservation cancelled");
    }
}
