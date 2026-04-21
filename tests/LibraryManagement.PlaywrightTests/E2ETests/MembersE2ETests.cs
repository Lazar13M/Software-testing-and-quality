using Microsoft.Playwright;

namespace LibraryManagement.PlaywrightTests.E2ETests;

[TestFixture]
public class MembersE2ETests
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
    public async Task AddMember_ThroughModal_MemberAppearsInList()
    {
        // Adding a member through the UI form should show them in the members list

        // Arrange
        await _page.GotoAsync(AppUrl);
        var email = $"e2e_{Guid.NewGuid():N}@test.com";

        // Navigate to Members section using GetByRole
        await _page.GetByRole(AriaRole.Button, new() { Name = "Members" }).ClickAsync();

        // Act — open modal and fill form using GetByRole and GetByLabel
        await _page.GetByRole(AriaRole.Button, new() { Name = "+ Add Member" }).ClickAsync();
        await _page.GetByLabel("Full Name").FillAsync("E2E Test Member");
        await _page.GetByLabel("Email").FillAsync(email);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Add Member", Exact = true }).ClickAsync();
        await Assertions.Expect(_page.Locator("#modal")).ToBeHiddenAsync(new() { Timeout = 5000 });

        // Assert — toast confirms success
        var toast = _page.Locator("#toast");
        await Assertions.Expect(toast).ToContainTextAsync("Member added successfully");

        // Verify the member appears in the list using GetByText
        var membersList = _page.Locator("#members-list");
        await Assertions.Expect(membersList).ToContainTextAsync("E2E Test Member");
    }

    [Test]
    public async Task MembersSection_NavigationWorks()
    {
        // Clicking Members nav button should show the members section

        // Arrange
        await _page.GotoAsync(AppUrl);

        // Act — navigate using GetByRole
        await _page.GetByRole(AriaRole.Button, new() { Name = "Members" }).ClickAsync();

        // Assert — the Members heading should be visible
        var membersHeading = _page.Locator("#members").GetByRole(AriaRole.Heading, new() { Name = "Members" });
        await Assertions.Expect(membersHeading).ToBeVisibleAsync();

        // The section should have the "active" class
        var membersSection = _page.Locator("#members");
        await Assertions.Expect(membersSection).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("active"));
    }
}
