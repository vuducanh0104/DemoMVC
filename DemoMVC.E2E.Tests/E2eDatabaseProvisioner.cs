using System.Security.Cryptography;
using DemoMVC.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.E2E.Tests;

internal sealed record E2eDatabaseSnapshot(
    string DatabasePath,
    string E2eHash,
    HashSet<string> InitialRoles,
    HashSet<(string RoleName, string ClaimType, string ClaimValue)> InitialPermissionClaims);

internal sealed record E2eDatabaseInspection(
    string IntegrityResult,
    int ForeignKeyViolations,
    HashSet<string> Tables,
    HashSet<string> Roles,
    HashSet<(string RoleName, string ClaimType, string ClaimValue)> PermissionClaims);

internal static class E2eDatabaseProvisioner
{
    private static readonly string[] RequiredTables =
    [
        "AspNetRoleClaims",
        "AspNetRoles",
        "AspNetUserRoles",
        "AspNetUsers",
        "Departments",
        "Student"
    ];

    public static E2eDatabaseSnapshot Prepare(string repositoryRoot)
    {
        var targetPath = Path.Combine(repositoryRoot, "App_E2E_Test.db");
        CreateDatabaseIfMissing(targetPath);

        var targetState = InspectReadOnly(targetPath);
        ValidateSchema(targetPath, targetState);
        return new E2eDatabaseSnapshot(
            targetPath,
            ComputeHash(targetPath),
            targetState.Roles,
            targetState.PermissionClaims);
    }

    private static void CreateDatabaseIfMissing(string targetPath)
    {
        if (File.Exists(targetPath))
        {
            return;
        }

        var directory = Path.GetDirectoryName(targetPath)
            ?? throw new InvalidOperationException("The E2E database path has no parent directory.");
        var temporaryPath = Path.Combine(
            directory,
            $".{Path.GetFileName(targetPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            using (new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
            }

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = temporaryPath,
                Mode = SqliteOpenMode.ReadWrite,
                ForeignKeys = true,
                Pooling = false
            }.ToString();
            var options = new DbContextOptionsBuilder<ApplicationDbcontext>()
                .UseSqlite(connectionString)
                .Options;

            using (var dbContext = new ApplicationDbcontext(options))
            {
                if (!dbContext.Database.EnsureCreated())
                {
                    throw new InvalidOperationException("A new E2E database was not initialized.");
                }
            }

            try
            {
                File.Move(temporaryPath, targetPath);
            }
            catch (IOException) when (File.Exists(targetPath))
            {
            }
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public static E2eDatabaseInspection InspectReadOnly(string path)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            ForeignKeys = true,
            Pooling = false
        }.ToString();
        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        using var integrityCommand = connection.CreateCommand();
        integrityCommand.CommandText = "PRAGMA integrity_check";
        var integrity = Convert.ToString(integrityCommand.ExecuteScalar())
            ?? throw new InvalidDataException($"SQLite integrity_check returned no result for '{Path.GetFileName(path)}'.");

        using var foreignKeyCommand = connection.CreateCommand();
        foreignKeyCommand.CommandText = "PRAGMA foreign_key_check";
        using var foreignKeyReader = foreignKeyCommand.ExecuteReader();
        var foreignKeyViolations = 0;
        while (foreignKeyReader.Read())
        {
            foreignKeyViolations++;
        }

        using var tablesCommand = connection.CreateCommand();
        tablesCommand.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table'";
        using var tablesReader = tablesCommand.ExecuteReader();
        var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (tablesReader.Read())
        {
            tables.Add(tablesReader.GetString(0));
        }

        var roles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var permissionClaims = new HashSet<(string RoleName, string ClaimType, string ClaimValue)>();
        if (tables.Contains("AspNetRoles") && tables.Contains("AspNetRoleClaims"))
        {
            using var rolesCommand = connection.CreateCommand();
            rolesCommand.CommandText = "SELECT Name FROM AspNetRoles WHERE Name IS NOT NULL";
            using var rolesReader = rolesCommand.ExecuteReader();
            while (rolesReader.Read())
            {
                roles.Add(rolesReader.GetString(0));
            }

            using var claimsCommand = connection.CreateCommand();
            claimsCommand.CommandText = """
                SELECT roles.Name, claims.ClaimType, claims.ClaimValue
                FROM AspNetRoleClaims AS claims
                INNER JOIN AspNetRoles AS roles ON roles.Id = claims.RoleId
                WHERE claims.ClaimType = 'permission'
                  AND roles.Name IS NOT NULL
                  AND claims.ClaimValue IS NOT NULL
                """;
            using var claimsReader = claimsCommand.ExecuteReader();
            while (claimsReader.Read())
            {
                permissionClaims.Add((
                    claimsReader.GetString(0),
                    claimsReader.GetString(1),
                    claimsReader.GetString(2)));
            }
        }

        return new E2eDatabaseInspection(
            integrity,
            foreignKeyViolations,
            tables,
            roles,
            permissionClaims);
    }

    public static string ComputeHash(string path)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var stream = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                return Convert.ToHexString(SHA256.HashData(stream));
            }
            catch (IOException) when (attempt < 5)
            {
                Thread.Sleep(100);
            }
        }
    }

    private static void ValidateSchema(string path, E2eDatabaseInspection inspection)
    {
        var missingTables = RequiredTables.Where(table => !inspection.Tables.Contains(table)).ToArray();
        if (missingTables.Length > 0)
        {
            throw new InvalidDataException(
                $"'{Path.GetFileName(path)}' is missing required tables: {string.Join(", ", missingTables)}.");
        }

        if (!string.Equals(inspection.IntegrityResult, "ok", StringComparison.OrdinalIgnoreCase) ||
            inspection.ForeignKeyViolations != 0)
        {
            throw new InvalidDataException(
                $"'{Path.GetFileName(path)}' failed SQLite checks: integrity={inspection.IntegrityResult}, foreign-key violations={inspection.ForeignKeyViolations}.");
        }
    }
}
