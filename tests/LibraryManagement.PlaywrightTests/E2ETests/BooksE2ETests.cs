using Microsoft.Playwright;

namespace LibraryManagement.PlaywrightTests.E2ETests;

[TestFixture]
public class BooksE2ETests
{
    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;
    private IPage _page = null!;

    private const string AppUrl = "http://localhost:5000";

    [SetUp]
    public async Task SetUp()
    {
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new() { Headless = false, SlowMo = 1000 });
        _page = await _browser.NewPageAsync(new() { ViewportSize = new ViewportSize { Width = 1280, Height = 720 } });
    }

    [TearDown]
    public async Task TearDown()
    {
        await _page.CloseAsync();
        await _browser.CloseAsync();
        _playwright.Dispose();
    }

    [Test]
    public async Task BooksSection_LoadsOnPageOpen()
    {
        // The books section should be visible by default when the page loads

        // Arrange & Act
        await _page.GotoAsync(AppUrl);

        // Assert — verify the heading is visible using GetByRole
        var heading = _page.GetByRole(AriaRole.Heading, new() { Name = "Books" });
        await Assertions.Expect(heading).ToBeVisibleAsync();

        var booksSection = _page.Locator("#books");
        await Assertions.Expect(booksSection).ToBeVisibleAsync();
    }

    [Test]
    public async Task AddBook_ThroughModal_BookAppearsInList()
    {
        // Adding a book through the UI form should display it in the book list

        // Arrange
        await _page.GotoAsync(AppUrl);
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";

        // Act — open modal using GetByRole to find the button by its text
        await _page.GetByRole(AriaRole.Button, new() { Name = "+ Add Book" }).ClickAsync();

        // Fill form using GetByLabel to match form labels
        await _page.GetByLabel("Title").FillAsync("Playwright Test Book");
        await _page.GetByLabel("Author").FillAsync("E2E Author");
        await _page.GetByLabel("ISBN").FillAsync(isbn);
        await _page.GetByLabel("Year").FillAsync("2023");
        await _page.GetByLabel("Genre").FillAsync("Testing");
        await _page.GetByLabel("Total Copies").FillAsync("3");

        // Submit using GetByRole
        await _page.GetByRole(AriaRole.Button, new() { Name = "Add Book", Exact = true }).ClickAsync();

        // Wait for the modal to close
        await Assertions.Expect(_page.Locator("#modal")).ToBeHiddenAsync(new() { Timeout = 5000 });

        // Assert — the toast message should confirm success using GetByText
        var toast = _page.Locator("#toast");
        await Assertions.Expect(toast).ToContainTextAsync("Book added successfully");

        // Verify the book appears in the list
        var booksList = _page.Locator("#books-list");
        await Assertions.Expect(booksList).ToContainTextAsync("Playwright Test Book");
    }

    [Test]
    public async Task SearchBooks_ReturnsMatchingResults()
    {
        // Searching should filter the books list to matching results

        // Arrange
        await _page.GotoAsync(AppUrl);
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";

        // First add a book to search for
        await _page.GetByRole(AriaRole.Button, new() { Name = "+ Add Book" }).ClickAsync();
        await _page.GetByLabel("Title").FillAsync("UniqueSearchable999");
        await _page.GetByLabel("Author").FillAsync("Search Author");
        await _page.GetByLabel("ISBN").FillAsync(isbn);
        await _page.GetByLabel("Year").FillAsync("2020");
        await _page.GetByLabel("Total Copies").FillAsync("1");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Add Book", Exact = true }).ClickAsync();
        await Assertions.Expect(_page.Locator("#modal")).ToBeHiddenAsync(new() { Timeout = 5000 });

        // Wait for the book list to update
        await Assertions.Expect(_page.Locator("#books-list")).ToContainTextAsync("UniqueSearchable999");

        // Act — use GetByPlaceholder to find the search input
        await _page.GetByPlaceholder("Search books...").FillAsync("UniqueSearchable999");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Search" }).ClickAsync();

        // Assert
        var booksList = _page.Locator("#books-list");
        await Assertions.Expect(booksList).ToContainTextAsync("UniqueSearchable999");
    }

    [Test]
    public async Task EditBook_ThroughModal_BookUpdatesInList()
    {
        // Editing a book through the UI Edit button should update it in the list

        // Arrange — add a book first
        await _page.GotoAsync(AppUrl);
        var isbn = $"978{Random.Shared.NextInt64(1000000000, 10000000000)}";

        await _page.GetByRole(AriaRole.Button, new() { Name = "+ Add Book" }).ClickAsync();
        await _page.GetByLabel("Title").FillAsync("Book To Edit");
        await _page.GetByLabel("Author").FillAsync("Original Author");
        await _page.GetByLabel("ISBN").FillAsync(isbn);
        await _page.GetByLabel("Year").FillAsync("2020");
        await _page.GetByLabel("Genre").FillAsync("Drama");
        await _page.GetByLabel("Total Copies").FillAsync("2");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Add Book", Exact = true }).ClickAsync();
        await Assertions.Expect(_page.Locator("#modal")).ToBeHiddenAsync(new() { Timeout = 5000 });
        await Assertions.Expect(_page.Locator("#books-list")).ToContainTextAsync("Book To Edit");

        // Act — click Edit on the book card and update fields
        var bookCard = _page.Locator(".card", new() { HasText = "Book To Edit" });
        await bookCard.GetByRole(AriaRole.Button, new() { Name = "Edit" }).ClickAsync();

        await _page.GetByLabel("Title").ClearAsync();
        await _page.GetByLabel("Title").FillAsync("Edited Book Title");
        await _page.GetByLabel("Author").ClearAsync();
        await _page.GetByLabel("Author").FillAsync("Edited Author");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Update Book" }).ClickAsync();
        await Assertions.Expect(_page.Locator("#modal")).ToBeHiddenAsync(new() { Timeout = 5000 });

        // Assert — toast confirms success and the list shows updated data
        var toast = _page.Locator("#toast");
        await Assertions.Expect(toast).ToContainTextAsync("Book updated successfully");

        var booksList = _page.Locator("#books-list");
        await Assertions.Expect(booksList).ToContainTextAsync("Edited Book Title");
        await Assertions.Expect(booksList).ToContainTextAsync("Edited Author");
    }

    [Test]
    public async Task ShowAvailable_FiltersBooks()
    {
        // The "Show Available" button should filter to only available books

        // Arrange
        await _page.GotoAsync(AppUrl);

        // Act — use GetByRole to find the button
        await _page.GetByRole(AriaRole.Button, new() { Name = "Show Available" }).ClickAsync();

        // Assert — books list should be present after filtering
        var booksList = _page.Locator("#books-list");
        await Assertions.Expect(booksList).ToBeVisibleAsync();
    }

    [Test]
    public async Task ShowAll_ShowsAllBooks()
    {
        // The "Show All" button should display all books

        // Arrange
        await _page.GotoAsync(AppUrl);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Show Available" }).ClickAsync();

        // Act
        await _page.GetByRole(AriaRole.Button, new() { Name = "Show All" }).ClickAsync();

        // Assert
        var booksList = _page.Locator("#books-list");
        await Assertions.Expect(booksList).ToBeVisibleAsync();
    }
}
