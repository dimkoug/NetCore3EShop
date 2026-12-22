using ShopProject.Application.Abstractions;
using ShopProject.Domain.Common;

namespace ShopProject.Infrastructure.Files;

/// <summary>
/// Keeps uploads in a folder that the web server publishes. Names are generated, so an upload can neither overwrite
/// another file nor choose its own path, and only types a browser will not run as a page are accepted.
/// </summary>
public sealed class LocalFileStorage(string rootPath) : IFileStorage
{
    /// <summary>Whoever serves the folder has to know a content type for each of these.</summary>
    public static IReadOnlySet<string> AllowedExtensions { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".avif", ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".odt", ".ods"
    };

    public bool Exists(string name) =>
        Path.GetFileName(name) == name && !name.Contains('\\') && File.Exists(Path.Combine(rootPath, name));

    public async Task<string> SaveAsync(Stream content, string originalFileName, CancellationToken ct = default)
    {
        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
            throw new DomainException($"Files of type '{extension}' are not allowed.");

        Directory.CreateDirectory(rootPath);
        var name = $"{Guid.CreateVersion7():N}{extension}";
        await using var file = new FileStream(Path.Combine(rootPath, name), FileMode.CreateNew);
        await content.CopyToAsync(file, ct);
        return name;
    }
}
