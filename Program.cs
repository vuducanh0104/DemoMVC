using DemoMVC.Data;
using DemoMVC.Authorization;
using DemoMVC.Models;
using DemoMVC.Services;
using DemoMVC.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var isE2EEnvironment = builder.Environment.IsEnvironment("E2E");
if (isE2EEnvironment)
{
    builder.WebHost.UseStaticWebAssets();
    var requiredEnvironmentSettings = new[]
    {
        "ConnectionStrings__DemoMvcDb",
        "Authentication__PublicOrigin"
    };
    var missingSettings = requiredEnvironmentSettings
        .Where(key => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(key)))
        .ToArray();
    if (missingSettings.Length > 0)
    {
        throw new InvalidOperationException(
            $"E2E startup requires environment-only configuration: {string.Join(", ", missingSettings)}.");
    }
}

var connectionString = DatabaseConnectionPolicy.ResolveConnectionString(
    builder.Environment.EnvironmentName,
    builder.Environment.ContentRootPath,
    builder.Configuration.GetConnectionString("DemoMvcDb"),
    Environment.GetEnvironmentVariable("ConnectionStrings__DemoMvcDb"));
if (builder.Environment.IsProduction())
{
    ProductionConfigurationPolicy.Validate(
        builder.Configuration["AllowedHosts"],
        builder.Configuration["Authentication:PublicOrigin"]);
}

builder.Services.AddDbContext<ApplicationDbcontext>(options =>
    options.UseSqlite(connectionString));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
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

builder.Services.AddAuthorization(options =>
{
    foreach (var permission in ApplicationPermissions.All)
    {
        options.AddPolicy(
            permission.Name,
            policy => policy.AddRequirements(new PermissionRequirement(permission.Name)));
    }
});
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddMemoryCache(options => options.SizeLimit = 50_000);
builder.Services.AddScoped<StudentImportPreviewStore>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.Name = "DemoMVC.Identity";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.SlidingExpiration = true;
});

builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection(EmailSettings.SectionName));
builder.Services.Configure<AuthenticationLinkSettings>(
    builder.Configuration.GetSection(AuthenticationLinkSettings.SectionName));
if (isE2EEnvironment)
{
    builder.Services.AddSingleton<IEmailService, E2eEmailSink>();
}
else
{
    builder.Services.AddTransient<IEmailService, EmailService>();
}

// Add services to the container.
builder.Services.AddControllersWithViews();

var app = builder.Build();

app.Logger.LogInformation(
    "Using SQLite database policy for environment {EnvironmentName}.",
    app.Environment.EnvironmentName);

if (IdentitySeedPolicy.ShouldRun(
        app.Environment.EnvironmentName,
        builder.Configuration.GetValue<bool>("IdentitySeed:Enabled")))
{
    await using var scope = app.Services.CreateAsyncScope();
    var services = scope.ServiceProvider;
    await IdentitySeedData.InitializeAsync(
        services,
        services.GetRequiredService<IConfiguration>(),
        services.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeedData"));
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
