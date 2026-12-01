using System.Net;

namespace DemoMVC.Configuration;

public static class ProductionConfigurationPolicy
{
    public static void Validate(string? allowedHosts, string? publicOrigin)
    {
        var hosts = string.IsNullOrWhiteSpace(allowedHosts)
            ? Array.Empty<string>()
            : allowedHosts.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        if (hosts.Length == 0 ||
            hosts.Any(host =>
                host.Contains('*') ||
                string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                IsLoopbackHost(host)))
        {
            throw new InvalidOperationException(
                "Production requires explicitly configured non-local AllowedHosts; wildcard and localhost values are not permitted.");
        }

        var settings = new AuthenticationLinkSettings
        {
            PublicOrigin = publicOrigin ?? string.Empty
        };
        var origin = settings.GetPublicOrigin();
        if (!string.Equals(origin.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            origin.IsLoopback ||
            !hosts.Contains(origin.Host, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Production requires an HTTPS PublicOrigin whose host is included in AllowedHosts.");
        }
    }

    private static bool IsLoopbackHost(string host)
    {
        var addressText = host.Trim('[', ']');
        return IPAddress.TryParse(addressText, out var address) &&
                   IPAddress.IsLoopback(address);
    }
}
