namespace LibraryManagement.Server.Models;

public enum ReservationStatus
{
    Pending,
    Fulfilled,
    Cancelled
}

public class Reservation
{
    public int Id { get; set; }

    public int BookId { get; set; }
    public Book Book { get; set; } = null!;

    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;

    public DateTime ReservationDate { get; set; } = DateTime.UtcNow;

    public ReservationStatus Status { get; set; } = ReservationStatus.Pending;
}
