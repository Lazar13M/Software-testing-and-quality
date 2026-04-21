using LibraryManagement.Server.Models;

namespace LibraryManagement.Server.Services;

public interface IBookService
{
    Task<Book> AddBook(Book book);
    Task<List<Book>> GetAllBooks();
    Task<List<Book>> GetAvailableBooks();
    Task<List<Book>> SearchByTitle(string query);
    Task<List<Book>> SearchByAuthor(string query);
    Task<Book?> GetBookById(int id);
    Task<Book> UpdateBook(int id, Book updatedBook);
}
