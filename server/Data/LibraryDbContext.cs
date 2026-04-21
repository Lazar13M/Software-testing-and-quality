using Microsoft.EntityFrameworkCore;
using LibraryManagement.Server.Models;

namespace LibraryManagement.Server.Data;

public class LibraryDbContext : DbContext
{
    public LibraryDbContext(DbContextOptions<LibraryDbContext> options) : base(options) { }

    public DbSet<Book> Books => Set<Book>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Loan> Loans => Set<Loan>();
    public DbSet<Reservation> Reservations => Set<Reservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Book>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.Title).IsRequired();
            entity.Property(b => b.Author).IsRequired();
            entity.Property(b => b.ISBN).IsRequired();
            entity.HasIndex(b => b.ISBN).IsUnique();
        });

        modelBuilder.Entity<Member>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.FullName).IsRequired();
            entity.Property(m => m.Email).IsRequired();
            entity.HasIndex(m => m.Email).IsUnique();
        });

        modelBuilder.Entity<Loan>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.HasOne(l => l.Book).WithMany(b => b.Loans).HasForeignKey(l => l.BookId);
            entity.HasOne(l => l.Member).WithMany(m => m.Loans).HasForeignKey(l => l.MemberId);
            entity.Property(l => l.FineAmount).HasColumnType("decimal(10,2)");
        });

        modelBuilder.Entity<Reservation>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.HasOne(r => r.Book).WithMany(b => b.Reservations).HasForeignKey(r => r.BookId);
            entity.HasOne(r => r.Member).WithMany(m => m.Reservations).HasForeignKey(r => r.MemberId);
        });
    }
}
