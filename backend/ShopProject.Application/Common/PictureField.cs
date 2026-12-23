using System.Diagnostics.CodeAnalysis;

namespace ShopProject.Application.Common;

/// <summary>The rule for every field that holds one picture.</summary>
public static class PictureField
{
    /// <summary>
    /// Null keeps the stored picture: a form without a new file has nothing to say about it. An empty text takes it away.
    /// </summary>
    public static string? Change(string? stored, string? sent) => sent switch { null => stored, "" => null, _ => sent };

    /// <summary>Whether a browser can show the file as a picture. Uploads can also be documents.</summary>
    public static bool IsPicture([NotNullWhen(true)] string? path) =>
        Path.GetExtension(path)?.ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" or ".avif" or ".svg";
}
