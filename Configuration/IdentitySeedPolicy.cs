namespace DemoMVC.Configuration;

public static class IdentitySeedPolicy
{
    public static bool ShouldRun(string environmentName, bool enabled) =>
        enabled &&
        string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase);
}
