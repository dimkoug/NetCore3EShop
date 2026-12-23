using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Common;
using ShopProject.Application.Content;
using ShopProject.Application.Models;
using ShopProject.Domain.Content;

namespace ShopProject.Api.Controllers;

/// <summary>What visitors read besides the products. Texts are plain text, whatever is in them.</summary>
[ApiController, Route("api")]
public class ContentController(IContentPages pages) : ControllerBase
{
    /// <param name="categoryId">Includes the categories below it.</param>
    [HttpGet("blog")]
    public async Task<ActionResult<PagedResult<ContentSummary>>> Blog(int? categoryId, int page = 1) =>
        await pages.ListPostsAsync(categoryId, page) is { } found ? WithAddresses(found) : NotFound();

    [HttpGet("blog/{id:int}")]
    public async Task<ActionResult<ContentDetails>> Post(int id) => Page(await pages.FindPostAsync(id));

    [HttpGet("blog/categories")]
    public Task<List<BlogCategoryLink>> BlogCategories() => pages.ListBlogCategoriesAsync();

    [HttpGet("events")]
    public async Task<PagedResult<EventSummary>> Events(int page = 1)
    {
        var found = await pages.ListEventsAsync(page);
        return found with { Items = [.. found.Items.Select(e => e with { Picture = Address(e.Picture) })] };
    }

    [HttpGet("events/{id:int}")]
    public async Task<ActionResult<EventPage>> Event(int id) =>
        await pages.FindEventAsync(id) is { } e ? e with { Pictures = Addresses(e.Pictures) } : NotFound();

    [HttpGet("press-releases")]
    public async Task<PagedResult<ContentSummary>> PressReleases(int page = 1) => WithAddresses(await pages.ListPressReleasesAsync(page));

    [HttpGet("press-releases/{id:int}")]
    public async Task<ActionResult<ContentDetails>> PressRelease(int id) => Page(await pages.FindPressReleaseAsync(id));

    /// <summary>Running offers that everyone can use.</summary>
    [HttpGet("offers")]
    public Task<List<PublicOffer>> Offers() => pages.ListOffersAsync();

    [HttpGet("banners")]
    public async Task<List<PublicBanner>> Banners([Required, EnumDataType(typeof(LocationType))] LocationType? location) =>
        [.. (await pages.ListBannersAsync(location!.Value)).Select(b => b with { Picture = Address(b.Picture) })];

    private ActionResult<ContentDetails> Page(ContentDetails? found) =>
        found is null ? NotFound() : found with { Pictures = Addresses(found.Pictures) };

    private static PagedResult<ContentSummary> WithAddresses(PagedResult<ContentSummary> found) =>
        found with { Items = [.. found.Items.Select(i => i with { Picture = Address(i.Picture) })] };

    /// <summary>Other than a product, content without a picture shows none.</summary>
    private static string? Address(string? path) => path is null ? null : ProductSummary.Address(path);

    private static List<string> Addresses(IReadOnlyList<string> paths) => [.. paths.Select(ProductSummary.Address)];
}
