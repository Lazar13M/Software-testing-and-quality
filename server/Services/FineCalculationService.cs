namespace LibraryManagement.Server.Services;

public class FineCalculationService : IFineCalculationService
{
    private const decimal FinePerDay = 50m;

    public decimal CalculateFine(DateTime dueDate, DateTime returnDate)
    {
        var daysLate = (returnDate.Date - dueDate.Date).Days;
        return daysLate <= 0 ? 0m : daysLate * FinePerDay;
    }
}
