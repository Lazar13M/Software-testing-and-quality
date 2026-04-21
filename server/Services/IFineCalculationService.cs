namespace LibraryManagement.Server.Services;

public interface IFineCalculationService
{
    decimal CalculateFine(DateTime dueDate, DateTime returnDate);
}
