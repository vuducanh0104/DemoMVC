using Microsoft.Data.Sqlite;

namespace DemoMVC.E2E.Tests;

public sealed class E2eDatabaseProvisionerTests
{
    [Fact]
    public void Prepare_CreatesOnlyAnIsolatedDatabaseAndDoesNotOverwriteIt()
    {
        var repositoryRoot = Directory.CreateTempSubdirectory("DemoMVC-E2E-Provisioner-").FullName;

        try
        {
            var snapshot = E2eDatabaseProvisioner.Prepare(repositoryRoot);
            var databaseHash = E2eDatabaseProvisioner.ComputeHash(snapshot.DatabasePath);

            Assert.True(File.Exists(snapshot.DatabasePath));
            Assert.False(File.Exists(Path.Combine(repositoryRoot, "App.db")));
            Assert.False(File.Exists(Path.Combine(repositoryRoot, "App_Test.db")));
            Assert.Equal("ok", E2eDatabaseProvisioner.InspectReadOnly(snapshot.DatabasePath).IntegrityResult);

            var secondSnapshot = E2eDatabaseProvisioner.Prepare(repositoryRoot);

            Assert.Equal(databaseHash, E2eDatabaseProvisioner.ComputeHash(snapshot.DatabasePath));
            Assert.Equal(snapshot.E2eHash, secondSnapshot.E2eHash);
            Assert.Empty(secondSnapshot.InitialRoles);
            AssertDepartmentSeeded(snapshot.DatabasePath);
        }
        finally
        {
            Directory.Delete(repositoryRoot, recursive: true);
        }
    }

    private static void AssertDepartmentSeeded(string databasePath)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString();
        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Departments";
        Assert.True(Convert.ToInt32(command.ExecuteScalar()) > 0);
    }
}
