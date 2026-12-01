using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Mvc.Routing;

namespace DemoMVC.Tests;

internal sealed class TestUrlHelper(ActionContext actionContext) : IUrlHelper
{
    public ActionContext ActionContext { get; } = actionContext;

    public string? Action(UrlActionContext context)
    {
        var path = $"/{context.Controller}/{context.Action}";
        return string.IsNullOrEmpty(context.Protocol)
            ? path
            : $"{context.Protocol}://{context.Host}{path}";
    }

    public string? Content(string? contentPath) => contentPath;

    public bool IsLocalUrl(string? url) =>
        !string.IsNullOrEmpty(url) &&
        url[0] == '/' &&
        (url.Length == 1 || (url[1] != '/' && url[1] != '\\'));

    public string? RouteUrl(UrlRouteContext context) => null;

    public string? Link(string? routeName, object? values) => null;
}
