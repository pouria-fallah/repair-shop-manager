using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RepairShop.Infrastructure.Data;
using Xunit;

namespace RepairShop.Tests;

public sealed class SqlServerFactAttribute : FactAttribute
{
    public const string ConnectionVariable = "RepairShop_TestSql";

    public SqlServerFactAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
            Skip = $"Set {ConnectionVariable} to enable disposable SQL Server integration databases.";
    }
}

internal sealed class SqlTestDatabase : IAsyncDisposable
{
    public SqlTestDatabase()
    {
        var server = Environment.GetEnvironmentVariable(SqlServerFactAttribute.ConnectionVariable)
            ?? throw new InvalidOperationException($"Set {SqlServerFactAttribute.ConnectionVariable} before running SQL tests.");
        var connection = new SqlConnectionStringBuilder(server);
        if (!string.IsNullOrEmpty(connection.AttachDBFilename))
            throw new InvalidOperationException("Integration tests need a server connection without AttachDBFilename.");

        connection.InitialCatalog = $"RepairShop_Test_{Guid.NewGuid():N}";
        Options = new DbContextOptionsBuilder<RepairDbContext>()
            .UseSqlServer(connection.ConnectionString, sql => sql.UseCompatibilityLevel(150)).Options;
    }

    public DbContextOptions<RepairDbContext> Options { get; }

    public RepairDbContext CreateContext() => new(Options);

    public async Task MigrateAsync(CancellationToken ct)
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync(ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync(CancellationToken.None);
    }
}
