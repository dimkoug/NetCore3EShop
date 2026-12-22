using Microsoft.AspNetCore.Mvc;

namespace ShopProject.MVC.Utilities;

public static class UrlExtensions
{
    /// <summary>Address of a stored picture: an uploaded file, or a file of the site itself if it starts with "/".</summary>
    public static string Picture(this IUrlHelper url, string path) => url.Content(path switch
    {
        null or "" => "~/images/placeholder.svg",
        ['/', ..] => "~" + path,
        _ => "~/uploaded_files/" + path
    });
}
