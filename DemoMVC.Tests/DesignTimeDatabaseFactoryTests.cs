using DemoMVC.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DesignTimeDatabaseFactoryCollection
{
    public const string Name = "Design-time database factory";
}

[Collection(DesignTimeDatabaseFactoryCollection.Name)]
public sealed class DesignTimeDatabaseFactoryTests
{
    [Fact]
    public async Task Factory_UsesTheTestingDatabaseWithoutOpeningIt()
    {
        var repositoryRoot = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            ".."));
        var temporaryRoot = Path.Combine(
            Path.GetTempPath(),
            "DemoMVC.DesignTimeTests",
            Guid.NewGuid().ToString("N"));
        var originalDirectory = Environment.CurrentDirectory;
        var originalAspNetEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var originalDotNetEnvironment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        var originalConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DemoMvcDb");

        try
        {
            Directory.CreateDirectory(temporaryRoot);
            File.Copy(
                Path.Combine(repositoryRoot, "appsettings.json"),
                Path.Combine(temporaryRoot, "appsettings.json"));
            File.Copy(
                Path.Combine(repositoryRoot, "appsettings.Testing.json"),
                Path.Combine(temporaryRoot, "appsettings.Testing.json"));
            File.WriteAllBytes(Path.Combine(temporaryRoot, "App_Test.db"), []);

            Environment.CurrentDirectory = temporaryRoot;
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Testing");
            Environment.SetEnvironmentVariable("ConnectionStrings__DemoMvcDb", null);

            await using var context = new ApplicationDbcontextFactory().CreateDbContext([]);
            var connection = Assert.IsType<SqliteConnection>(context.Database.GetDbConnection());
            var settings = new SqliteConnectionStringBuilder(connection.ConnectionString);

            Assert.Equal(
                Path.GetFullPath(Path.Combine(temporaryRoot, "App_Test.db")),
                settings.DataSource);
            Assert.Equal(SqliteOpenMode.ReadWrite, settings.Mode);
            Assert.Equal(System.Data.ConnectionState.Closed, connection.State);
        }
        finally
        {
            Environment.CurrentDirectory = originalDirectory;
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", originalAspNetEnvironment);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", originalDotNetEnvironment);
            Environment.SetEnvironmentVariable("ConnectionStrings__DemoMvcDb", originalConnectionString);
            if (Directory.Exists(temporaryRoot))
            {
                Directory.Delete(temporaryRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void Factory_RequiresAnExplicitProductionDatabaseAndDoesNotFallBackToAppDb()
    {
        var repositoryRoot = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            ".."));
        var originalDirectory = Environment.CurrentDirectory;
        var originalAspNetEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var originalDotNetEnvironment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        var originalConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DemoMvcDb");

        try
        {
            Environment.CurrentDirectory = repositoryRoot;
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Production");
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Production");
            Environment.SetEnvironmentVariable("ConnectionStrings__DemoMvcDb", null);

            var exception = Assert.Throws<InvalidOperationException>(
                () => new ApplicationDbcontextFactory().CreateDbContext([]));

            Assert.Contains("ConnectionStrings__DemoMvcDb", exception.Message);
        }
        finally
        {
            Environment.CurrentDirectory = originalDirectory;
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", originalAspNetEnvironment);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", originalDotNetEnvironment);
            Environment.SetEnvironmentVariable("ConnectionStrings__DemoMvcDb", originalConnectionString);
        }
    }

    [Fact]
    public void Factory_RejectsConflictingEnvironmentVariables()
    {
        var originalAspNetEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var originalDotNetEnvironment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");

        try
        {
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Testing");

            var exception = Assert.Throws<InvalidOperationException>(
                () => new ApplicationDbcontextFactory().CreateDbContext([]));

            Assert.Contains("must match", exception.Message);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", originalAspNetEnvironment);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", originalDotNetEnvironment);
        }
    }
}
