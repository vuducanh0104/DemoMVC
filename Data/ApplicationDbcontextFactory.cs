using DemoMVC.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DemoMVC.Data;

public sealed class ApplicationDbcontextFactory : IDesignTimeDbContextFactory<ApplicationDbcontext>
{
    public ApplicationDbcontext CreateDbContext(string[] args)
    {
        var contentRootPath = Directory.GetCurrentDirectory();
        var aspNetEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var dotNetEnvironment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        aspNetEnvironment = string.IsNullOrWhiteSpace(aspNetEnvironment) ? null : aspNetEnvironment.Trim();
        dotNetEnvironment = string.IsNullOrWhiteSpace(dotNetEnvironment) ? null : dotNetEnvironment.Trim();
        if (aspNetEnvironment is not null &&
            dotNetEnvironment is not null &&
            !string.Equals(aspNetEnvironment, dotNetEnvironment, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "ASPNETCORE_ENVIRONMENT and DOTNET_ENVIRONMENT must match when using the design-time database factory.");
        }

        var environmentName = aspNetEnvironment ?? dotNetEnvironment ?? "Production";
        var configuration = new ConfigurationBuilder()
            .SetBasePath(contentRootPath)
            .AddJsonFile("appsettings.json")
            .AddJsonFile($"appsettings.{environmentName}.json", optional: true)
            .AddEnvironmentVariables()
            .Build();
        var connectionString = DatabaseConnectionPolicy.ResolveConnectionString(
            environmentName,
            contentRootPath,
            configuration.GetConnectionString("DemoMvcDb"),
            Environment.GetEnvironmentVariable("ConnectionStrings__DemoMvcDb"));

        var options = new DbContextOptionsBuilder<ApplicationDbcontext>()
            .UseSqlite(connectionString)
            .Options;

        return new ApplicationDbcontext(options);
    }
}
