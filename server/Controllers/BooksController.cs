using Microsoft.AspNetCore.Mvc;
using LibraryManagement.Server.Models;
using LibraryManagement.Server.Services;

namespace LibraryManagement.Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BooksController : ControllerBase
{
    private readonly IBookService _bookService;

    public BooksController(IBookService bookService)
    {
        _bookService = bookService;
    }

    [HttpGet]
    public async Task<ActionResult<List<Book>>> GetAll()
    {
        return await _bookService.GetAllBooks();
    }

    [HttpGet("available")]
    public async Task<ActionResult<List<Book>>> GetAvailable()
    {
        return await _bookService.GetAvailableBooks();
    }

    [HttpGet("search")]
    public async Task<ActionResult<List<Book>>> Search([FromQuery] string? q)
    {
        if (string.IsNullOrWhiteSpace(q))
            return BadRequest(new { error = "Search query is required." });

        var byTitle = await _bookService.SearchByTitle(q);
        var byAuthor = await _bookService.SearchByAuthor(q);

        var combined = byTitle
            .Union(byAuthor, new BookComparer())
            .ToList();

        return combined;
    }

    [HttpPost]
    public async Task<ActionResult<Book>> Create(Book book)
    {
        try
        {
            var created = await _bookService.AddBook(book);
            return CreatedAtAction(nameof(GetAll), new { id = created.Id }, created);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<Book>> Update(int id, Book book)
    {
        try
        {
            var updated = await _bookService.UpdateBook(id, book);
            return Ok(updated);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    private class BookComparer : IEqualityComparer<Book>
    {
        public bool Equals(Book? x, Book? y) => x?.Id == y?.Id;
        public int GetHashCode(Book obj) => obj.Id.GetHashCode();
    }
}
