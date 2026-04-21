using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Server.Models;

public class Book
{
    public int Id { get; set; }

    [Required]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string Author { get; set; } = string.Empty;

    [Required]
    public string ISBN { get; set; } = string.Empty;

    public int Year { get; set; }

    public int TotalCopies { get; set; }

    public int AvailableCopies { get; set; }

    public string Genre { get; set; } = string.Empty;

    public ICollection<Loan> Loans { get; set; } = new List<Loan>();
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
}
