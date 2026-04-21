using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using LibraryManagement.Server.Data;

namespace LibraryManagement.Tests;


public abstract class TestBase
{
    private SqliteConnection _connection = null!;
    protected LibraryDbContext Context = null!;

    [SetUp]
    public void BaseSetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<LibraryDbContext>()
            .UseSqlite(_connection)
            .Options;

        Context = new LibraryDbContext(options);
        Context.Database.EnsureCreated();
    }

    [TearDown]
    public void BaseTearDown()
    {
        Context.Dispose();
        _connection.Close();
        _connection.Dispose();
    }
}
