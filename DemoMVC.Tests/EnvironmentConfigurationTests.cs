using DemoMVC.Configuration;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;

namespace DemoMVC.Tests;

public sealed class EnvironmentConfigurationTests
{
    [Theory]
    [InlineData("Development", "App.db")]
    [InlineData("Testing", "App_Test.db")]
    [InlineData("E2E", "App_E2E_Test.db")]
    public void DatabasePolicy_UsesOnlyTheDatabaseAssignedToEnvironment(
        string environmentName,
        string databaseFileName)
    {
        using var directory = new TemporaryDirectory();
        directory.CreateFile(databaseFileName);

        var connectionString = DatabaseConnectionPolicy.ResolveConnectionString(
            environmentName,
            directory.Root,
            $"Data Source={databaseFileName};Mode=ReadWriteCreate");
        var sqlite = new SqliteConnectionStringBuilder(connectionString);

        Assert.Equal(Path.GetFullPath(Path.Combine(directory.Root, databaseFileName)), sqlite.DataSource);
        Assert.Equal(SqliteOpenMode.ReadWrite, sqlite.Mode);
    }

    [Theory]
    [InlineData("Development", "App_Test.db")]
    [InlineData("Testing", "App.db")]
    [InlineData("E2E", "App_Test.db")]
    public void DatabasePolicy_RejectsDatabaseAssignedToAnotherEnvironment(
        string environmentName,
        string databaseFileName)
    {
        using var directory = new TemporaryDirectory();
        directory.CreateFile(databaseFileName);

        Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionPolicy.ResolveConnectionString(
                environmentName,
                directory.Root,
                $"Data Source={databaseFileName}"));
    }

    [Fact]
    public void DatabasePolicy_RequiresAnExplicitProductionConnectionAndRejectsLocalDatabaseFiles()
    {
        using var directory = new TemporaryDirectory();
        var appDatabase = directory.CreateFile("App.db");

        var missingEnvironmentConnection = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionPolicy.ResolveConnectionString(
                "Production",
                directory.Root,
                $"Data Source={appDatabase}",
                productionEnvironmentConnectionString: null));
        Assert.Contains("ConnectionStrings__DemoMvcDb", missingEnvironmentConnection.Message);

        Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionPolicy.ResolveConnectionString(
                "Production",
                directory.Root,
                $"Data Source={appDatabase}",
                productionEnvironmentConnectionString: $"Data Source={appDatabase}"));
    }

    [Fact]
    public void DatabasePolicy_AcceptsAnExplicitExistingProductionDatabase()
    {
        using var directory = new TemporaryDirectory();
        var productionDatabase = directory.CreateFile("production.sqlite");

        var connectionString = DatabaseConnectionPolicy.ResolveConnectionString(
            "Production",
            directory.Root,
            "Data Source=App.db",
            productionEnvironmentConnectionString: $"Data Source={productionDatabase};Mode=ReadWriteCreate");
        var sqlite = new SqliteConnectionStringBuilder(connectionString);

        Assert.Equal(Path.GetFullPath(productionDatabase), sqlite.DataSource);
        Assert.Equal(SqliteOpenMode.ReadWrite, sqlite.Mode);
    }

    [Fact]
    public void DatabasePolicy_DoesNotCreateAMissingDatabase()
    {
        using var directory = new TemporaryDirectory();
        var expectedPath = Path.Combine(directory.Root, "App.db");

        Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionPolicy.ResolveConnectionString(
                "Development",
                directory.Root,
                "Data Source=App.db"));

        Assert.False(File.Exists(expectedPath));
    }

    [Theory]
    [InlineData("Development", false, false)]
    [InlineData("Development", true, true)]
    [InlineData("Testing", true, false)]
    [InlineData("E2E", true, false)]
    [InlineData("Production", true, false)]
    public void IdentitySeedPolicy_OnlyEnablesExplicitDevelopmentSeeding(
        string environmentName,
        bool enabled,
        bool expected)
    {
        Assert.Equal(expected, IdentitySeedPolicy.ShouldRun(environmentName, enabled));
    }

    [Fact]
    public void MissingIdentitySeedEnabledSettingDefaultsToDisabled()
    {
        var configuration = new ConfigurationBuilder().Build();

        Assert.False(configuration.GetValue<bool>("IdentitySeed:Enabled"));
    }

    [Fact]
    public void ProductionConfigurationPolicy_RejectsLocalHostsAndWildcard()
    {
        Assert.Throws<InvalidOperationException>(() =>
            ProductionConfigurationPolicy.Validate("*", "https://example.test"));
        Assert.Throws<InvalidOperationException>(() =>
            ProductionConfigurationPolicy.Validate(
                "localhost;127.0.0.1",
                "https://localhost"));
    }

    [Fact]
    public void ProductionConfigurationPolicy_RequiresHttpsOriginMatchingAllowedHost()
    {
        ProductionConfigurationPolicy.Validate(
            "demo.example",
            "https://demo.example");

        Assert.Throws<InvalidOperationException>(() =>
            ProductionConfigurationPolicy.Validate(
                "demo.example",
                "http://demo.example"));
        Assert.Throws<InvalidOperationException>(() =>
            ProductionConfigurationPolicy.Validate(
                "another.example",
                "https://demo.example"));
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "DemoMVC.EnvironmentTests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public string CreateFile(string fileName)
        {
            var path = Path.Combine(Root, fileName);
            File.WriteAllBytes(path, Array.Empty<byte>());
            return path;
        }

        public void Dispose()
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}
