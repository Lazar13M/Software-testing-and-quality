using Microsoft.Playwright;

namespace LibraryManagement.PlaywrightTests.E2ETests;

[TestFixture]
public class LoansE2ETests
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

    private async Task<(int BookId, int MemberId)> SeedBookAndMemberViaApi()
    {
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";
        var bookResp = await _api.PostAsync("books", new()
        {
            DataObject = new
            {
                title = "E2E Loan Book",
                author = "Author",
                isbn,
                year = 2020,
                totalCopies = 5
            }
        });
        var bookId = (await bookResp.JsonAsync())!.Value.GetProperty("id").GetInt32();

        var memResp = await _api.PostAsync("members", new()
        {
            DataObject = new
            {
                fullName = "E2E Loan Member",
                email = $"e2e_loan_{Guid.NewGuid():N}@test.com"
            }
        });
        var memberId = (await memResp.JsonAsync())!.Value.GetProperty("id").GetInt32();

        return (bookId, memberId);
    }

    [Test]
    public async Task BorrowBook_ThroughModal_ShowsSuccessToast()
    {
        // Borrowing a book through the UI should show a success message

        // Arrange
        var (bookId, memberId) = await SeedBookAndMemberViaApi();
        await _page.GotoAsync(AppUrl);

        // Navigate to Loans section using GetByRole
        await _page.GetByRole(AriaRole.Button, new() { Name = "Loans" }).ClickAsync();

        // Act — open borrow modal and select from dropdowns
        await _page.GetByRole(AriaRole.Button, new() { Name = "+ Borrow Book" }).ClickAsync();
        await _page.GetByLabel("Member").SelectOptionAsync(new SelectOptionValue { Value = memberId.ToString() });
        await _page.GetByLabel("Book").SelectOptionAsync(new SelectOptionValue { Value = bookId.ToString() });
        await _page.GetByRole(AriaRole.Button, new() { Name = "Borrow", Exact = true }).ClickAsync();
        await Assertions.Expect(_page.Locator("#modal")).ToBeHiddenAsync(new() { Timeout = 5000 });

        // Assert — toast confirms success
        var toast = _page.Locator("#toast");
        await Assertions.Expect(toast).ToContainTextAsync("Book borrowed successfully");
    }

    [Test]
    public async Task ActiveLoans_AfterBorrow_ShowsLoan()
    {
        // After borrowing, the active loans view should show the loan

        // Arrange — seed data and borrow via API
        var (bookId, memberId) = await SeedBookAndMemberViaApi();
        await _api.PostAsync("loans/borrow", new()
        {
            DataObject = new { memberId, bookId }
        });

        await _page.GotoAsync(AppUrl);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Loans" }).ClickAsync();

        // Act — select member from dropdown and view active loans
        await _page.Locator("#loan-member-select").SelectOptionAsync(new SelectOptionValue { Value = memberId.ToString() });
        await _page.GetByRole(AriaRole.Button, new() { Name = "Active Loans" }).ClickAsync();

        // Assert — the loan should appear in the list with the book title
        var loansList = _page.Locator("#loans-list");
        await Assertions.Expect(loansList).ToContainTextAsync("E2E Loan Book");
    }

    [Test]
    public async Task ReturnBook_ThroughUI_ShowsSuccessToast()
    {
        // Returning a book through the UI button should show a success message

        // Arrange
        var (bookId, memberId) = await SeedBookAndMemberViaApi();
        await _api.PostAsync("loans/borrow", new()
        {
            DataObject = new { memberId, bookId }
        });

        await _page.GotoAsync(AppUrl);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Loans" }).ClickAsync();

        // Select member and view active loans
        await _page.Locator("#loan-member-select").SelectOptionAsync(new SelectOptionValue { Value = memberId.ToString() });
        await _page.GetByRole(AriaRole.Button, new() { Name = "Active Loans" }).ClickAsync();

        // Wait for the loan to appear, then click Return Book using GetByRole
        await Assertions.Expect(_page.Locator("#loans-list")).ToContainTextAsync("E2E Loan Book");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Return Book" }).ClickAsync();

        // Assert
        var toast = _page.Locator("#toast");
        await Assertions.Expect(toast).ToContainTextAsync("returned");
    }

    [Test]
    public async Task LoanHistory_ShowsAllLoans()
    {
        // Loan history should include both active and returned loans

        // Arrange — borrow and return via API
        var (bookId, memberId) = await SeedBookAndMemberViaApi();
        var borrowResp = await _api.PostAsync("loans/borrow", new()
        {
            DataObject = new { memberId, bookId }
        });
        var loanId = (await borrowResp.JsonAsync())!.Value.GetProperty("id").GetInt32();
        await _api.PostAsync($"loans/return/{loanId}");

        await _page.GotoAsync(AppUrl);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Loans" }).ClickAsync();

        // Act — select member and view loan history using GetByRole
        await _page.Locator("#loan-member-select").SelectOptionAsync(new SelectOptionValue { Value = memberId.ToString() });
        await _page.GetByRole(AriaRole.Button, new() { Name = "Loan History" }).ClickAsync();

        // Assert — the returned loan should appear in history
        var loansList = _page.Locator("#loans-list");
        await Assertions.Expect(loansList).ToContainTextAsync("E2E Loan Book");
    }
}
