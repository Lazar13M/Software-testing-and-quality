using LibraryManagement.Server.Models;
using LibraryManagement.Server.Services;

namespace LibraryManagement.Tests;

[TestFixture]
public class MemberServiceTests : TestBase
{
    private MemberService _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new MemberService(Context);
    }

    private Member CreateValidMember(string email = "test@example.com") => new()
    {
        FullName = "John Doe",
        Email = email
    };

    // --- AddMember: Happy path with Assert.Multiple ---

    [Test]
    public async Task AddMember_WithValidData_ReturnsMemberWithCorrectState()
    {
        // Happy path: valid member should be persisted with service-set membership date

        // Arrange
        var member = CreateValidMember();
        member.MembershipDate = new DateTime(2000, 1, 1); // caller provides old date

        // Act
        var before = DateTime.UtcNow;
        var result = await _sut.AddMember(member);
        var after = DateTime.UtcNow;

        // Assert — Assert.Multiple ensures all assertions run even if one fails
        Assert.Multiple(() =>
        {
            Assert.That(result.Id, Is.GreaterThan(0));
            Assert.That(result.FullName, Is.EqualTo("John Doe"));
            Assert.That(result.Email, Is.EqualTo("test@example.com"));
            Assert.That(result.MembershipDate, Is.InRange(before, after)); // service overrides caller date
        });
    }

    // --- AddMember: Name/Email validation with [Values] ---

    [Test]
    public void AddMember_WithInvalidName_ThrowsArgumentException(
        [Values("", "   ")] string invalidName)
    {
        // Both empty and whitespace-only names should be rejected

        // Arrange
        var member = CreateValidMember();
        member.FullName = invalidName;

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.AddMember(member));
        Assert.That(ex!.Message, Does.Contain("FullName cannot be empty"));
    }

    [Test]
    public void AddMember_WithInvalidEmail_ThrowsArgumentException(
        [Values("", "   ")] string invalidEmail)
    {
        // Both empty and whitespace-only emails should be rejected

        // Arrange
        var member = CreateValidMember();
        member.Email = invalidEmail;

        // Act & Assert
        var ex = Assert.ThrowsAsync<ArgumentException>(() => _sut.AddMember(member));
        Assert.That(ex!.Message, Does.Contain("Email cannot be empty"));
    }

    // --- GetAllMembers / GetMemberById with Assert.Multiple ---

    [Test]
    public async Task GetAllMembers_ReturnsCorrectCounts()
    {
        // Covers empty database and multiple members scenarios

        // Arrange
        var emptyResult = await _sut.GetAllMembers();
        var m1 = await _sut.AddMember(CreateValidMember("alice@test.com"));
        var m2 = await _sut.AddMember(CreateValidMember("bob@test.com"));

        // Act
        var result = await _sut.GetAllMembers();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(emptyResult, Is.Empty);
            Assert.That(result, Has.Count.EqualTo(2));
            Assert.That(m1.Id, Is.Not.EqualTo(m2.Id));
        });
    }

    [Test]
    public async Task GetMemberById_ReturnsCorrectResult()
    {
        // Valid ID returns member, invalid ID returns null

        // Arrange
        var member = await _sut.AddMember(CreateValidMember());

        // Act
        var found = await _sut.GetMemberById(member.Id);
        var notFound = await _sut.GetMemberById(999);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(found, Is.Not.Null);
            Assert.That(found!.FullName, Is.EqualTo("John Doe"));
            Assert.That(notFound, Is.Null);
        });
    }
}
