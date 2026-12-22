namespace ShopProject.MVC;

/// <summary>
/// Headers that limit what a page can do in the browser. Scripts and styles only run from files of the shop itself, so views
/// must not contain any: no script blocks, no onclick and the like, no style attributes.
/// </summary>
public static class ContentPolicy
{
    // Bootstrap's icons are data: pictures. For signing in through another site, form-action needs that site too.
    private const string Policy =
        "default-src 'self'; img-src 'self' data:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public static void UseContentPolicy(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        // At the last moment, because the error page starts with empty headers.
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = Policy;
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            return Task.CompletedTask;
        });
        return next(context);
    });
}
