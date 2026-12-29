using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using FlowForge.Data.Context;

namespace FlowForge.IntegrationTests.Data.Context;

internal sealed class SqliteTestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public SqliteTestDatabase()
    {
        try
        {
            _connection.Open();
            _connection.CreateFunction<string, int>("LEN", value => value.Length);

            using FlowForgeDbContext context = CreateContext();
            using SqliteCommand schema = _connection.CreateCommand();
            // SQLite uses TEXT for the SQL Server model's unbounded strings.
            schema.CommandText = context.Database.GenerateCreateScript().Replace("nvarchar(max)", "TEXT", StringComparison.OrdinalIgnoreCase);
            schema.ExecuteNonQuery();
        }
        catch
        {
            _connection.Dispose();
            throw;
        }
    }

    public FlowForgeDbContext CreateContext(params IInterceptor[] interceptors)
    {
        DbContextOptions<FlowForgeDbContext> options = new DbContextOptionsBuilder<FlowForgeDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(interceptors)
            .Options;
        return new FlowForgeDbContext(options);
    }

    public void Dispose() => _connection.Dispose();
}
