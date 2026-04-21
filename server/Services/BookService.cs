using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using LibraryManagement.Server.Data;
using LibraryManagement.Server.Models;

namespace LibraryManagement.Server.Services;

public class BookService : IBookService
{
    private readonly LibraryDbContext _context;

    public BookService(LibraryDbContext context)
    {
        _context = context;
    }

    public async Task<Book> AddBook(Book book)
    {
        if (string.IsNullOrWhiteSpace(book.Title))
            throw new ArgumentException("Title cannot be empty.");

        if (string.IsNullOrWhiteSpace(book.Author))
            throw new ArgumentException("Author cannot be empty.");

        if (book.Year < 1000 || book.Year > DateTime.UtcNow.Year)
            throw new ArgumentException("Year must be between 1000 and the current year.");

        if (book.TotalCopies <= 0)
            throw new ArgumentException("TotalCopies must be greater than 0.");

        if (!IsValidIsbn(book.ISBN))
            throw new ArgumentException("Invalid ISBN format.");

        book.ISBN = book.ISBN.Replace("-", "").Replace(" ", "");

        var duplicate = await _context.Books.AnyAsync(b => b.ISBN == book.ISBN);
        if (duplicate)
            throw new ArgumentException("A book with this ISBN already exists.");

        book.AvailableCopies = book.TotalCopies;

        _context.Books.Add(book);
        await _context.SaveChangesAsync();
        return book;
    }

    public async Task<List<Book>> GetAllBooks()
    {
        return await _context.Books.ToListAsync();
    }

    public async Task<List<Book>> GetAvailableBooks()
    {
        return await _context.Books.Where(b => b.AvailableCopies > 0).ToListAsync();
    }

    public async Task<List<Book>> SearchByTitle(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return new List<Book>();

        return await _context.Books
            .Where(b => b.Title.ToLower().Contains(query.ToLower()))
            .ToListAsync();
    }

    public async Task<List<Book>> SearchByAuthor(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return new List<Book>();

        return await _context.Books
            .Where(b => b.Author.ToLower().Contains(query.ToLower()))
            .ToListAsync();
    }

    public async Task<Book?> GetBookById(int id)
    {
        return await _context.Books.FindAsync(id);
    }

    public async Task<Book> UpdateBook(int id, Book updatedBook)
    {
        var book = await _context.Books.FindAsync(id);
        if (book == null)
            throw new KeyNotFoundException($"Book with ID {id} not found.");

        if (string.IsNullOrWhiteSpace(updatedBook.Title))
            throw new ArgumentException("Title cannot be empty.");

        if (string.IsNullOrWhiteSpace(updatedBook.Author))
            throw new ArgumentException("Author cannot be empty.");

        if (updatedBook.Year < 1000 || updatedBook.Year > DateTime.UtcNow.Year)
            throw new ArgumentException("Year must be between 1000 and the current year.");

        if (updatedBook.TotalCopies <= 0)
            throw new ArgumentException("TotalCopies must be greater than 0.");

        if (!IsValidIsbn(updatedBook.ISBN))
            throw new ArgumentException("Invalid ISBN format.");

        updatedBook.ISBN = updatedBook.ISBN.Replace("-", "").Replace(" ", "");

        if (updatedBook.ISBN != book.ISBN)
        {
            var duplicate = await _context.Books.AnyAsync(b => b.ISBN == updatedBook.ISBN && b.Id != id);
            if (duplicate)
                throw new ArgumentException("A book with this ISBN already exists.");
        }

        var copiesDiff = updatedBook.TotalCopies - book.TotalCopies;
        var newAvailable = book.AvailableCopies + copiesDiff;
        if (newAvailable < 0)
            throw new ArgumentException("Cannot reduce TotalCopies below the number of currently loaned copies.");

        book.Title = updatedBook.Title;
        book.Author = updatedBook.Author;
        book.ISBN = updatedBook.ISBN;
        book.Year = updatedBook.Year;
        book.Genre = updatedBook.Genre;
        book.TotalCopies = updatedBook.TotalCopies;
        book.AvailableCopies = newAvailable;

        await _context.SaveChangesAsync();
        return book;
    }

    private static bool IsValidIsbn(string isbn)
    {
        if (string.IsNullOrWhiteSpace(isbn))
            return false;

        var cleaned = isbn.Replace("-", "").Replace(" ", "");
        return Regex.IsMatch(cleaned, @"^(\d{10}|\d{13})$");
    }
}
