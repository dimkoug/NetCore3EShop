using Microsoft.AspNetCore.StaticFiles;

namespace ShopProject.Api;

/// <summary>
/// The pictures and documents in wwwroot, which need no sign-in. Only the types that can be uploaded are served, so that
/// no upload is shown as a page or script of the site.
/// </summary>
public static class PublicFiles
{
    private static readonly Dictionary<string, string> Uploadable = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".gif"] = "image/gif",
        [".webp"] = "image/webp", [".avif"] = "image/avif", [".pdf"] = "application/pdf", [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xls"] = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".odt"] = "application/vnd.oasis.opendocument.text", [".ods"] = "application/vnd.oasis.opendocument.spreadsheet"
    };

    /// <summary>What is served from the folder of uploads.</summary>
    public static IEnumerable<string> Extensions => Uploadable.Keys;

    public static void UsePublicFiles(this IApplicationBuilder app)
    {
        // SVG can contain scripts, so only the shop's own pictures may be that.
        var own = new Dictionary<string, string>(Uploadable, StringComparer.OrdinalIgnoreCase) { [".svg"] = "image/svg+xml" };
        app.UseWhen(context => context.Request.Path.StartsWithSegments("/images"),
            images => images.UseStaticFiles(Options(own)));
        app.UseStaticFiles(Options(Uploadable));
    }

    private static StaticFileOptions Options(Dictionary<string, string> types) => new()
    {
        ContentTypeProvider = new FileExtensionContentTypeProvider(types),
        // nginx sets it too, but the API can also be asked directly.
        OnPrepareResponse = file => file.Context.Response.Headers.XContentTypeOptions = "nosniff"
    };
}
