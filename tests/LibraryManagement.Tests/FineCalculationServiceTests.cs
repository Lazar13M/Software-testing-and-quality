using LibraryManagement.Server.Services;

namespace LibraryManagement.Tests;

[TestFixture]
public class FineCalculationServiceTests
{
    private FineCalculationService _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new FineCalculationService();
    }

    // --- On-time and early returns: no fine ---

    [TestCase(0, 0, Description = "Returned on due date")]
    [TestCase(0, -5, Description = "Returned 5 days early")]
    [TestCase(0, -150, Description = "Returned 150 days early")]
    public void CalculateFine_WhenReturnedOnTimeOrEarly_ReturnsZero(decimal expectedFine, int returnDayOffset)
    {
        // No fine should be charged when the book is returned on or before the due date

        // Arrange
        var dueDate = new DateTime(2025, 6, 1);
        var returnDate = dueDate.AddDays(returnDayOffset);

        // Act
        var fine = _sut.CalculateFine(dueDate, returnDate);

        // Assert
        Assert.That(fine, Is.EqualTo(expectedFine));
    }

    // --- Late returns: 50 RSD per day ---

    [TestCase(1, ExpectedResult = 50, Description = "1 day late = 50 RSD")]
    [TestCase(7, ExpectedResult = 350, Description = "7 days late = 350 RSD")]
    [TestCase(30, ExpectedResult = 1500, Description = "30 days late = 1500 RSD")]
    public decimal CalculateFine_WhenReturnedLate_ReturnsCorrectFine(int daysLate)
    {
        // Fine is 50 RSD per day overdue; using ExpectedResult for cleaner assertions

        // Arrange
        var dueDate = new DateTime(2025, 1, 15);
        var returnDate = dueDate.AddDays(daysLate);

        // Act & Assert (ExpectedResult compares automatically)
        return _sut.CalculateFine(dueDate, returnDate);
    }

    // --- Random days late: formula verification ---

    [Test]
    public void CalculateFine_WithRandomDaysLate_MatchesFormula(
        [Random(1, 100, 3)] int daysLate)
    {
        // Verify the fine formula (daysLate * 50) with random values
        // [Random] generates 3 distinct random values between 1 and 100

        // Arrange
        var dueDate = new DateTime(2025, 1, 1);
        var returnDate = dueDate.AddDays(daysLate);

        // Act
        var fine = _sut.CalculateFine(dueDate, returnDate);

        // Assert
        Assert.That(fine, Is.EqualTo(daysLate * 50m));
    }
}
