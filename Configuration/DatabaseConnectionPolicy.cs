using Microsoft.Data.Sqlite;

namespace DemoMVC.Configuration;

public static class DatabaseConnectionPolicy
{
    public static string ResolveConnectionString(
        string environmentName,
        string contentRootPath,
        string? configuredConnectionString,
        string? productionEnvironmentConnectionString = null)
    {
        var isProduction = string.Equals(
            environmentName,
            "Production",
            StringComparison.OrdinalIgnoreCase);
        var connectionString = isProduction
            ? productionEnvironmentConnectionString
            : configuredConnectionString;
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(isProduction
                ? "Production requires ConnectionStrings__DemoMvcDb from the deployment environment."
                : $"Connection string 'DemoMvcDb' is required in the {environmentName} environment.");
        }

        var expectedFileName = environmentName.ToUpperInvariant() switch
        {
            "DEVELOPMENT" => "App.db",
            "TESTING" => "App_Test.db",
            "E2E" => "App_E2E_Test.db",
            "PRODUCTION" => null,
            _ => throw new InvalidOperationException(
                $"SQLite database policy is not defined for environment '{environmentName}'.")
        };

        SqliteConnectionStringBuilder sqlite;
        try
        {
            sqlite = new SqliteConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException(
                $"The configured connection string for {environmentName} is not a valid SQLite connection string.");
        }

        if (string.IsNullOrWhiteSpace(sqlite.DataSource) ||
            string.Equals(sqlite.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase) ||
            sqlite.Mode == SqliteOpenMode.Memory)
        {
            throw new InvalidOperationException(
                $"The {environmentName} environment must use an existing SQLite database file.");
        }

        string resolvedPath;
        try
        {
            if (isProduction && !Path.IsPathRooted(sqlite.DataSource))
            {
                throw new InvalidOperationException(
                    "Production requires an absolute SQLite database path from the deployment environment.");
            }

            resolvedPath = Path.GetFullPath(
                sqlite.DataSource,
                Path.GetFullPath(contentRootPath));
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException(
                $"The configured SQLite database path for {environmentName} is invalid.");
        }
        catch (NotSupportedException)
        {
            throw new InvalidOperationException(
                $"The configured SQLite database path for {environmentName} is invalid.");
        }
        catch (PathTooLongException)
        {
            throw new InvalidOperationException(
                $"The configured SQLite database path for {environmentName} is invalid.");
        }

        if (expectedFileName is not null)
        {
            var expectedPath = Path.GetFullPath(
                Path.Combine(contentRootPath, expectedFileName));
            if (!string.Equals(
                    resolvedPath,
                    expectedPath,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Refusing to start: {environmentName} must use {expectedFileName} in the application content root.");
            }
        }
        else if (new[]
                 {
                     "App.db",
                     "App_Test.db",
                     "App_E2E_Test.db",
                     "App_Before_2_2_2.db",
                     "App_Before_2_2_5.db"
                 }.Contains(Path.GetFileName(resolvedPath), StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Production must not use a local development, test, E2E, or backup database.");
        }

        if (!File.Exists(resolvedPath))
        {
            throw new InvalidOperationException(
                $"The configured SQLite database file for {environmentName} does not exist; automatic database creation is disabled.");
        }

        sqlite.DataSource = resolvedPath;
        sqlite.Mode = SqliteOpenMode.ReadWrite;
        return sqlite.ToString();
    }
}
