using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PetroVision.DAL.Context;

namespace PetroVision.BLL.Tests.Infrastructure;

// A real relational database per test class: SQLite in memory, alive while the connection is open.
// Each CreateContext() is a fresh DbContext (like a new HTTP request) on the same data.
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;

    public TestDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using var db = CreateContext();
        db.Database.EnsureCreated();
    }

    public PetroVisionDbContext CreateContext()
        => new(new DbContextOptionsBuilder<PetroVisionDbContext>().UseSqlite(_connection).Options);

    public void Dispose() => _connection.Dispose();
}
