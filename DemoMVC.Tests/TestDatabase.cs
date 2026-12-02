using System.Security.Claims;
using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Tests;

internal sealed class TestDatabase : IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;

    private TestDatabase(
        SqliteConnection connection,
        ServiceProvider provider,
        AsyncServiceScope scope)
    {
        _connection = connection;
        _provider = provider;
        _scope = scope;
        DbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbcontext>();
    }

    public ApplicationDbcontext DbContext { get; }
    public IServiceProvider Services => _scope.ServiceProvider;

    public static async Task<TestDatabase> CreateAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllersWithViews();
        services.AddDbContext<ApplicationDbcontext>(options => options.UseSqlite(connection));
        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.User.RequireUniqueEmail = false;
                options.SignIn.RequireConfirmedEmail = false;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddEntityFrameworkStores<ApplicationDbcontext>()
            .AddDefaultTokenProviders();
        services.AddMemoryCache(options => options.SizeLimit = 5_000);
        services.AddScoped<StudentImportPreviewStore>();
        services.AddSingleton<TestEmailSink>();
        services.AddSingleton<IEmailService>(provider => provider.GetRequiredService<TestEmailSink>());

        var provider = services.BuildServiceProvider(validateScopes: true);
        var scope = provider.CreateAsyncScope();
        var database = new TestDatabase(connection, provider, scope);
        await database.DbContext.Database.EnsureCreatedAsync();
        return database;
    }

    public T PrepareController<T>(
        T controller,
        ClaimsPrincipal? user = null,
        bool ajax = false)
        where T : Controller
    {
        var httpContext = new DefaultHttpContext
        {
            RequestServices = Services,
            User = user ?? new ClaimsPrincipal(new ClaimsIdentity())
        };
        if (ajax)
        {
            httpContext.Request.Headers["X-Requested-With"] = "XMLHttpRequest";
        }

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };
        controller.Url = new UrlHelper(new ActionContext(
            httpContext,
            new RouteData(),
            new ActionDescriptor()));
        return controller;
    }

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
