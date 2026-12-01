using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Tests;

public sealed class DatabaseSafetyTests
{
    [Fact]
    public async Task InMemoryTestDatabase_PassesIntegrityChecks()
    {
        await using var testDatabase = await TestDatabase.CreateAsync();
        var connection = (SqliteConnection)testDatabase.DbContext.Database.GetDbConnection();

        using var integrityCommand = connection.CreateCommand();
        integrityCommand.CommandText = "PRAGMA integrity_check";
        Assert.Equal("ok", integrityCommand.ExecuteScalar());

        using var foreignKeyCommand = connection.CreateCommand();
        foreignKeyCommand.CommandText = "PRAGMA foreign_key_check";
        using var reader = foreignKeyCommand.ExecuteReader();
        Assert.False(reader.Read());
    }
}
