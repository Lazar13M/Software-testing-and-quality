using Microsoft.Playwright;

namespace LibraryManagement.PlaywrightTests.ApiTests;

[TestFixture]
public class MembersApiTests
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

    [Test]
    public async Task PostMember_WithValidData_Returns201()
    {
        // Happy path: creating a new member via the API

        // Arrange
        var payload = new
        {
            fullName = "API Test Member",
            email = $"api_{Guid.NewGuid():N}@test.com"
        };

        // Act
        var response = await _api.PostAsync("members", new() { DataObject = payload });

        // Assert
        Assert.That(response.Status, Is.EqualTo(201));
        var body = await response.JsonAsync();
        Assert.That(body?.GetProperty("fullName").GetString(), Is.EqualTo("API Test Member"));
    }

    [Test]
    public async Task PostMember_WithEmptyName_Returns400()
    {
        // Missing name should fail validation

        // Arrange
        var payload = new
        {
            fullName = "",
            email = "test@test.com"
        };

        // Act
        var response = await _api.PostAsync("members", new() { DataObject = payload });

        // Assert
        Assert.That(response.Status, Is.EqualTo(400));
    }

    [Test]
    public async Task PostMember_WithEmptyEmail_Returns400()
    {
        // Missing email should fail validation

        // Arrange
        var payload = new
        {
            fullName = "Test",
            email = ""
        };

        // Act
        var response = await _api.PostAsync("members", new() { DataObject = payload });

        // Assert
        Assert.That(response.Status, Is.EqualTo(400));
    }

    [Test]
    public async Task GetMembers_ReturnsListOfMembers()
    {
        // GET /members should return a JSON array

        // Arrange - none

        // Act
        var response = await _api.GetAsync("members");

        // Assert
        Assert.That(response.Ok, Is.True);
        var body = await response.JsonAsync();
        Assert.That(body?.GetArrayLength(), Is.GreaterThanOrEqualTo(0));
    }
}
