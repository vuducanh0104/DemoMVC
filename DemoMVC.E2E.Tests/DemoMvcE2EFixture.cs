using System.Diagnostics;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using DemoMVC.Authorization;
using DemoMVC.Data;
using DemoMVC.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace DemoMVC.E2E.Tests;

public sealed class DemoMvcE2EFixture : IAsyncLifetime
{
    private static readonly string[] DefaultRoles = ["Admin", "Manager", "User"];
    private readonly ConcurrentQueue<string> _hostOutput = new();
    private Process? _host;
    private Task? _stdoutReader;
    private Task? _stderrReader;
    private IPlaywright? _playwright;
    private string? _certificatePath;
    private string? _certificatePassword;

    public string RepositoryRoot { get; private set; } = string.Empty;
    public string BaseUrl { get; private set; } = string.Empty;
    public string RunId { get; private set; } = string.Empty;
    public string AdminUserName { get; private set; } = string.Empty;
    public string AdminPassword { get; private set; } = string.Empty;
    public string ManagerUserName { get; private set; } = string.Empty;
    public string ManagerPassword { get; private set; } = string.Empty;
    public string UserUserName { get; private set; } = string.Empty;
    public string UserPassword { get; private set; } = string.Empty;
    public string UnconfirmedUserName { get; private set; } = string.Empty;
    public string UnconfirmedPassword { get; private set; } = string.Empty;
    public string StudentEmailPrefix { get; private set; } = string.Empty;
    public string DepartmentCode { get; private set; } = string.Empty;
    public string DepartmentNamePrefix { get; private set; } = string.Empty;
    public string AvailableDepartmentCode { get; private set; } = string.Empty;
    internal E2eDatabaseSnapshot DatabaseSnapshot { get; private set; } = default!;
    public IBrowser Browser { get; private set; } = default!;

    public async Task InitializeAsync()
    {
        RepositoryRoot = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            ".."));
        RunId = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        AdminUserName = $"E2E_TEST_ADMIN_{RunId}";
        ManagerUserName = $"E2E_TEST_MANAGER_{RunId}";
        UserUserName = $"E2E_TEST_USER_{RunId}";
        UnconfirmedUserName = $"E2E_TEST_UNCONFIRMED_{RunId}";
        AdminPassword = CreatePassword();
        ManagerPassword = CreatePassword();
        UserPassword = CreatePassword();
        UnconfirmedPassword = CreatePassword();
        StudentEmailPrefix = $"e2e_test_{RunId.ToLowerInvariant()}_";
        DepartmentCode = $"E2E{RunId[..7]}";
        DepartmentNamePrefix = $"E2E_TEST_{RunId}_";

        DatabaseSnapshot = E2eDatabaseProvisioner.Prepare(RepositoryRoot);
        AvailableDepartmentCode = ReadAvailableDepartmentCode(DatabaseSnapshot.DatabasePath);
        BaseUrl = $"https://127.0.0.1:{GetAvailablePort()}";
        _certificatePath = Path.Combine(Path.GetTempPath(), $"DemoMVC-E2E-{RunId}.pfx");
        _certificatePassword = CreatePassword();

        try
        {
            CreateEphemeralCertificate(_certificatePath, _certificatePassword);
            StartHost();
            await WaitForHostAsync();
            await CreateTestAccountsAsync();
            _playwright = await Playwright.CreateAsync();
            Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = true
            });
        }
        catch
        {
            await StopHostAsync();
            await CleanupOwnedDataAsync();
            DeleteCertificate();
            throw;
        }
    }

    public async Task<BrowserTestSession> OpenPageAsync(
        int width = 1440,
        int height = 900)
    {
        var context = await Browser.NewContextAsync(new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = true,
            ViewportSize = new ViewportSize { Width = width, Height = height }
        });
        var page = await context.NewPageAsync();
        var pageErrors = new ConcurrentQueue<string>();
        var failedRequests = new ConcurrentQueue<string>();
        page.PageError += (_, error) => pageErrors.Enqueue(error);
        page.Response += (_, response) =>
        {
            if (response.Status >= 400)
            {
                var path = Uri.TryCreate(response.Url, UriKind.Absolute, out var uri)
                    ? uri.AbsolutePath
                    : response.Url;
                failedRequests.Enqueue($"{response.Status} {path}");
            }
        };
        page.RequestFailed += (_, request) =>
        {
            var path = Uri.TryCreate(request.Url, UriKind.Absolute, out var uri)
                ? uri.AbsolutePath
                : request.Url;
            failedRequests.Enqueue($"Request failed {path}");
        };
        return new BrowserTestSession(context, page, pageErrors, failedRequests);
    }

    public string StudentEmail(string suffix) =>
        StudentEmailPrefix + suffix + "@example.test";

    public string StudentName(string suffix) =>
        $"E2E_TEST_{RunId}_{suffix}";

    public async Task DisposeAsync()
    {
        if (Browser is not null)
        {
            await Browser.CloseAsync();
        }

        _playwright?.Dispose();
        await StopHostAsync();
        await CleanupOwnedDataAsync();
        DeleteCertificate();
    }

    private void StartHost()
    {
        var appAssembly = Path.Combine(RepositoryRoot, "bin", "Test", "net10.0", "DemoMVC.dll");
        if (!File.Exists(appAssembly))
        {
            throw new FileNotFoundException(
                "Build DemoMVC with the Test configuration before starting the E2E host.",
                appAssembly);
        }

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabaseSnapshot.DatabasePath,
            Mode = SqliteOpenMode.ReadWrite,
            Cache = SqliteCacheMode.Shared,
            ForeignKeys = true
        }.ToString();

        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = RepositoryRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add(appAssembly);
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "E2E";
        startInfo.Environment["DOTNET_ENVIRONMENT"] = "E2E";
        startInfo.Environment["ASPNETCORE_URLS"] = BaseUrl;
        startInfo.Environment["ConnectionStrings__DemoMvcDb"] = connectionString;
        startInfo.Environment["Authentication__PublicOrigin"] = BaseUrl;
        startInfo.Environment["ASPNETCORE_Kestrel__Certificates__Default__Path"] = _certificatePath!;
        startInfo.Environment["ASPNETCORE_Kestrel__Certificates__Default__Password"] = _certificatePassword!;

        _host = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        if (!_host.Start())
        {
            throw new InvalidOperationException("The E2E web host process did not start.");
        }

        _stdoutReader = DrainOutputAsync(_host.StandardOutput);
        _stderrReader = DrainOutputAsync(_host.StandardError);
    }

    private async Task WaitForHostAsync()
    {
        using var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(2) };
        var deadline = DateTime.UtcNow.AddSeconds(45);

        while (DateTime.UtcNow < deadline)
        {
            if (_host is null || _host.HasExited)
            {
                throw new InvalidOperationException(
                    $"E2E host exited before readiness. Output: {RecentHostOutput()}");
            }

            try
            {
                using var response = await client.GetAsync($"{BaseUrl}/Account/Login");
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException)
            {
            }

            await Task.Delay(250);
        }

        throw new TimeoutException($"E2E host was not ready. Output: {RecentHostOutput()}");
    }

    private async Task CreateTestAccountsAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbcontext>(options =>
            options.UseSqlite(new SqliteConnectionStringBuilder
            {
                DataSource = DatabaseSnapshot.DatabasePath,
                Mode = SqliteOpenMode.ReadWrite,
                Cache = SqliteCacheMode.Shared,
                ForeignKeys = true
            }.ToString()));
        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.User.RequireUniqueEmail = false;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
            })
            .AddEntityFrameworkStores<ApplicationDbcontext>()
            .AddDefaultTokenProviders();

        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var scope = provider.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        foreach (var roleName in DefaultRoles)
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var createRole = await roleManager.CreateAsync(new IdentityRole(roleName));
            if (!createRole.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not create E2E role '{roleName}': " +
                    string.Join("; ", createRole.Errors.Select(error => error.Code)));
            }
        }

        var managerRole = await roleManager.FindByNameAsync("Manager")
            ?? throw new InvalidOperationException("The E2E Manager role could not be loaded.");
        var managerClaims = await roleManager.GetClaimsAsync(managerRole);
        foreach (var permission in ApplicationPermissions.ManagerDefaults)
        {
            if (managerClaims.Any(claim =>
                    claim.Type == ApplicationPermissions.ClaimType &&
                    claim.Value == permission))
            {
                continue;
            }

            var addClaim = await roleManager.AddClaimAsync(
                managerRole,
                new System.Security.Claims.Claim(ApplicationPermissions.ClaimType, permission));
            if (!addClaim.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not configure E2E Manager permission '{permission}'.");
            }
        }

        if (await userManager.FindByNameAsync(AdminUserName) is not null)
        {
            throw new InvalidOperationException("A generated E2E Admin identity already exists.");
        }

        var admin = new ApplicationUser
        {
            UserName = AdminUserName,
            Email = $"{AdminUserName.ToLowerInvariant()}@example.test",
            EmailConfirmed = true
        };
        var createAdmin = await userManager.CreateAsync(admin, AdminPassword);
        if (!createAdmin.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not create the E2E Admin identity: " +
                string.Join("; ", createAdmin.Errors.Select(error => error.Code)));
        }

        var addAdminRole = await userManager.AddToRoleAsync(admin, "Admin");
        if (!addAdminRole.Succeeded)
        {
            await userManager.DeleteAsync(admin);
            throw new InvalidOperationException("Could not assign the E2E Admin role.");
        }

        await CreateAccountAsync(userManager, roleManager, ManagerUserName, "Manager", confirmed: true);
        await CreateAccountAsync(userManager, roleManager, UserUserName, "User", confirmed: true);
        await CreateAccountAsync(
            userManager,
            roleManager,
            UnconfirmedUserName,
            "User",
            confirmed: false);
    }

    private async Task CreateAccountAsync(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        string userName,
        string roleName,
        bool confirmed)
    {
        if (await userManager.FindByNameAsync(userName) is not null)
        {
            throw new InvalidOperationException(
                $"A generated E2E test identity already exists for role '{roleName}'.");
        }

        if (!await roleManager.RoleExistsAsync(roleName))
        {
            throw new InvalidOperationException($"Required E2E role '{roleName}' was not seeded.");
        }

        var user = new ApplicationUser
        {
            UserName = userName,
            Email = $"{userName.ToLowerInvariant()}@example.test",
            EmailConfirmed = confirmed
        };
        var create = await userManager.CreateAsync(user, roleName == "Manager" ? ManagerPassword :
            roleName == "User" && userName == UserUserName ? UserPassword : UnconfirmedPassword);
        if (!create.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not create an E2E test identity for role '{roleName}': " +
                string.Join("; ", create.Errors.Select(error => error.Code)));
        }

        var addRole = await userManager.AddToRoleAsync(user, roleName);
        if (!addRole.Succeeded)
        {
            await userManager.DeleteAsync(user);
            throw new InvalidOperationException(
                $"Could not assign an E2E test identity to role '{roleName}': " +
                string.Join("; ", addRole.Errors.Select(error => error.Code)));
        }
    }

    private async Task CleanupOwnedDataAsync()
    {
        if (DatabaseSnapshot is null || !File.Exists(DatabaseSnapshot.DatabasePath))
        {
            return;
        }

        var expectedPath = Path.GetFullPath(Path.Combine(RepositoryRoot, "App_E2E_Test.db"));
        if (!string.Equals(
                Path.GetFullPath(DatabaseSnapshot.DatabasePath),
                expectedPath,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Refusing E2E cleanup outside App_E2E_Test.db.");
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbcontext>(options =>
            options.UseSqlite(new SqliteConnectionStringBuilder
            {
                DataSource = expectedPath,
                Mode = SqliteOpenMode.ReadWrite,
                Cache = SqliteCacheMode.Shared,
                ForeignKeys = true
            }.ToString()));
        services.AddIdentity<ApplicationUser, IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbcontext>()
            .AddDefaultTokenProviders();

        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbcontext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        var ownedStudents = await dbContext.Student
            .Where(student => student.Email.StartsWith(StudentEmailPrefix))
            .ToListAsync();
        dbContext.Student.RemoveRange(ownedStudents);

        var ownedDepartments = await dbContext.Departments
            .Where(department =>
                department.DepartmentCode == DepartmentCode ||
                department.Name.StartsWith(DepartmentNamePrefix))
            .ToListAsync();
        dbContext.Departments.RemoveRange(ownedDepartments);
        await dbContext.SaveChangesAsync();

        foreach (var userName in new[]
                 {
                     AdminUserName,
                     ManagerUserName,
                     UserUserName,
                     UnconfirmedUserName
                 })
        {
            if (string.IsNullOrEmpty(userName))
            {
                continue;
            }

            var user = await userManager.FindByNameAsync(userName);
            if (user is null)
            {
                continue;
            }

            var result = await userManager.DeleteAsync(user);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not clean E2E-owned user '{userName}': " +
                    string.Join("; ", result.Errors.Select(error => error.Code)));
            }
        }

        foreach (var roleName in DefaultRoles)
        {
            var role = await roleManager.FindByNameAsync(roleName);
            if (role is null)
            {
                continue;
            }

            if (!DatabaseSnapshot.InitialRoles.Contains(roleName))
            {
                if ((await userManager.GetUsersInRoleAsync(roleName)).Count != 0)
                {
                    throw new InvalidOperationException(
                        $"A role created during E2E now contains an untracked user: '{roleName}'.");
                }

                var delete = await roleManager.DeleteAsync(role);
                if (!delete.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Could not clean E2E-created role '{roleName}'.");
                }

                continue;
            }

            var existingClaims = await roleManager.GetClaimsAsync(role);
            foreach (var claim in existingClaims.Where(claim => claim.Type == "permission"))
            {
                if (claim.Value is null ||
                    DatabaseSnapshot.InitialPermissionClaims.Contains((roleName, claim.Type, claim.Value)))
                {
                    continue;
                }

                var remove = await roleManager.RemoveClaimAsync(role, claim);
                if (!remove.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Could not restore pre-E2E permissions for role '{roleName}'.");
                }
            }
        }
    }

    private static string ReadAvailableDepartmentCode(string databasePath)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT DepartmentCode FROM Departments ORDER BY DepartmentCode LIMIT 1";
        return Convert.ToString(command.ExecuteScalar())
            ?? throw new InvalidDataException("App_E2E_Test.db has no department available for student tests.");
    }

    private void CreateEphemeralCertificate(string path, string password)
    {
        if (File.Exists(path))
        {
            throw new IOException("The generated E2E certificate path already exists; refusing to overwrite it.");
        }

        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=localhost",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        using var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddMinutes(-2),
            DateTimeOffset.UtcNow.AddHours(12));
        File.WriteAllBytes(path, certificate.Export(X509ContentType.Pfx, password));
    }

    private void DeleteCertificate()
    {
        if (_certificatePath is not null && File.Exists(_certificatePath))
        {
            File.Delete(_certificatePath);
        }
    }

    private async Task StopHostAsync()
    {
        if (_host is null)
        {
            return;
        }

        if (!_host.HasExited)
        {
            _host.Kill(entireProcessTree: true);
            await _host.WaitForExitAsync();
        }

        if (_stdoutReader is not null)
        {
            await _stdoutReader;
        }
        if (_stderrReader is not null)
        {
            await _stderrReader;
        }

        _host.Dispose();
        _host = null;
    }

    private async Task DrainOutputAsync(StreamReader reader)
    {
        while (await reader.ReadLineAsync() is { } line)
        {
            _hostOutput.Enqueue(line);
            while (_hostOutput.Count > 100)
            {
                _hostOutput.TryDequeue(out _);
            }
        }
    }

    private string RecentHostOutput() => string.Join(Environment.NewLine, _hostOutput);

    private static string CreatePassword() =>
        $"E2e!{Convert.ToHexString(RandomNumberGenerator.GetBytes(18))}a7";

    private static int GetAvailablePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}

public sealed class BrowserTestSession(
    IBrowserContext context,
    IPage page,
    ConcurrentQueue<string> pageErrors,
    ConcurrentQueue<string> failedRequests) : IAsyncDisposable
{
    public IPage Page { get; } = page;
    public IReadOnlyCollection<string> PageErrors => pageErrors.ToArray();
    public IReadOnlyCollection<string> FailedRequests => failedRequests.ToArray();

    public async Task RunAsync(string testName, Func<IPage, Task> test)
    {
        try
        {
            await test(Page);
        }
        catch
        {
            var directory = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..",
                "..",
                "..",
                "..",
                "TestResults",
                "E2E-Screenshots"));
            Directory.CreateDirectory(directory);
            var safeName = Regex.Replace(testName, "[^A-Za-z0-9_-]", "_");
            var screenshot = Path.Combine(directory, $"{safeName}-{DateTime.UtcNow:yyyyMMddHHmmssfff}.png");
            try
            {
                await Page.ScreenshotAsync(new PageScreenshotOptions
                {
                    Path = screenshot,
                    FullPage = true
                });
                Console.WriteLine($"E2E failure screenshot: {screenshot}");
            }
            catch (PlaywrightException exception)
            {
                Console.WriteLine($"Could not capture E2E failure screenshot: {exception.Message}");
            }

            if (!failedRequests.IsEmpty)
            {
                Console.WriteLine($"Failed browser requests: {string.Join("; ", failedRequests)}");
            }

            if (!pageErrors.IsEmpty)
            {
                Console.WriteLine($"Browser page errors: {string.Join("; ", pageErrors)}");
            }

            throw;
        }
    }

    public async ValueTask DisposeAsync() => await context.CloseAsync();
}
