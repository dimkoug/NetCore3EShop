using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Domain.Common;

namespace ShopProject.Api.Controllers.Manage;

/// <param name="Name">What to save in a picture field.</param>
public sealed record Upload(string Name, string Url);

/// <summary>Pictures for the content of the shop. No SVG: it can contain scripts.</summary>
[ApiController, Route("api/manage/uploads"), Authorize(Roles = Roles.Owner)]
public class UploadsController(IFileStorage storage) : ControllerBase
{
    private const int MaxMegabytes = 10;

    [HttpPost]
    public async Task<Upload> Post(IFormFile? file)
    {
        if (file is null || file.Length == 0) throw new DomainException("Choose a picture.");
        if (file.Length > MaxMegabytes * 1024 * 1024)
            throw new DomainException($"The picture is larger than {MaxMegabytes} MB.");
        if (file.FileName.AsSpan().ContainsAny('/', '\\'))
            throw new DomainException("The name of a file cannot contain a path.");

        await using var content = file.OpenReadStream();
        var start = new byte[32];
        var length = await content.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false);
        if (!IsPicture(Path.GetExtension(file.FileName).ToLowerInvariant(), start.AsSpan(0, length)))
            throw new DomainException("Choose a JPG, PNG, GIF, WebP or AVIF picture.");

        content.Position = 0;
        var name = await storage.SaveAsync(content, file.FileName);
        return new Upload(name, ProductSummary.Address(name));
    }

    /// <summary>A file name can claim anything, so the content has to start like the picture it says it is.</summary>
    private static bool IsPicture(string extension, ReadOnlySpan<byte> start) => extension switch
    {
        ".jpg" or ".jpeg" => start.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]),
        ".png" => start.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        ".gif" => start.StartsWith("GIF87a"u8) || start.StartsWith("GIF89a"u8),
        ".webp" => start.Length >= 12 && start.StartsWith("RIFF"u8) && start[8..].StartsWith("WEBP"u8),
        // The first box names the kinds of content, the main one first.
        ".avif" => start.Length >= 12 && start[4..].StartsWith("ftyp"u8)
            && (start[8..].IndexOf("avif"u8) >= 0 || start[8..].IndexOf("avis"u8) >= 0),
        _ => false
    };
}
