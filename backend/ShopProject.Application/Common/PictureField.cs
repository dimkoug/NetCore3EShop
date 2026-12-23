namespace ShopProject.Application.Common;

/// <summary>The rule for every field that holds one picture.</summary>
public static class PictureField
{
    /// <summary>
    /// Null keeps the stored picture: a form without a new file has nothing to say about it. An empty text takes it away.
    /// </summary>
    public static string? Change(string? stored, string? sent) => sent switch { null => stored, "" => null, _ => sent };
}
