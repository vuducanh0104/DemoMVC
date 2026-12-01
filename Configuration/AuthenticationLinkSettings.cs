namespace DemoMVC.Configuration;

public sealed class AuthenticationLinkSettings
{
    public const string SectionName = "Authentication";

    public string PublicOrigin { get; set; } = string.Empty;

    public Uri GetPublicOrigin()
    {
        if (!Uri.TryCreate(PublicOrigin, UriKind.Absolute, out var origin) ||
            (origin.Scheme != Uri.UriSchemeHttp && origin.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(origin.Host) ||
            !string.IsNullOrEmpty(origin.UserInfo) ||
            origin.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(origin.Query) ||
            !string.IsNullOrEmpty(origin.Fragment))
        {
            throw new InvalidOperationException(
                "Configuration 'Authentication:PublicOrigin' must be an absolute HTTP/HTTPS origin without a path, query, or fragment.");
        }

        return origin;
    }
}
