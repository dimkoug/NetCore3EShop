using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Application.Ordering;
using ShopProject.Domain.Ordering;

namespace ShopProject.Api.Controllers.Manage;

// One class per section; what they can all do is in ManageController.

[Route("api/manage/orders")]
public class ManageOrdersController(ICrudService<OrderModel> service, IOwnerList<OrderModel> orders)
    : ManageController<OrderModel>(service)
{
    /// <summary>Searches name, email and order number.</summary>
    protected override Task<PagedResult<OrderModel>> PageAsync(int page, string? q) => orders.SearchAsync(q, page, ListSizes.Page);

    /// <summary>Sends, cancels and so on. An order lists the steps that are possible now.</summary>
    [HttpPost("{id:int}/steps")]
    public async Task<IActionResult> TakeStep(int id, OrderStepRequest request, [FromServices] IOrderProgress progress) =>
        await progress.TakeStepAsync(id, request.Step!.Value) ? NoContent() : NotFound();
}

public sealed record OrderStepRequest([Required] OrderStep? Step);

public sealed record StockRequest(int? Stock, int? Expected);

public sealed record AttributeRequest(int FeatureAttributeId);

[Route("api/manage/products")]
public class ManageProductsController(
    ICrudService<ProductModel> service, IProductCatalog catalog, IProductAttributeService attributes)
    : ManageController<ProductModel>(service)
{
    /// <summary>The products with these ids, or otherwise the first ones whose title contains the text.</summary>
    [HttpGet("options")]
    public async Task<IEnumerable<Option>> Options([FromQuery] int[] ids, string? q = null) =>
        ids.Length > 0
            ? (await catalog.GetTitlesAsync(ids)).Select(p => new Option(p.Key, p.Value))
            : (await catalog.ListAllAsync(q, 1, ListSizes.Options)).Items.Select(p => new Option(p.Id, p.Title));

    /// <summary>Sets the stock, or stops counting with null. Refused if it is no longer the expected one.</summary>
    [HttpPut("{id:int}/stock")]
    public async Task<IActionResult> PutStock(int id, StockRequest request, [FromServices] IStockService stock) =>
        await stock.CorrectAsync(id, request.Stock, request.Expected) ? NoContent() : NotFound();

    [HttpPost("{id:int}/attributes")]
    public async Task<IActionResult> AddAttribute(int id, AttributeRequest request)
    {
        if (await Service.GetAsync(id) is null) return NotFound();
        await attributes.AddAsync(id, request.FeatureAttributeId);
        return NoContent();
    }

    [HttpDelete("{id:int}/attributes/{featureAttributeId:int}")]
    public async Task<IActionResult> RemoveAttribute(int id, int featureAttributeId)
    {
        if (await Service.GetAsync(id) is null) return NotFound();
        await attributes.RemoveAsync(id, featureAttributeId);
        return NoContent();
    }

    protected override Task<PagedResult<ProductModel>> PageAsync(int page, string? q) => catalog.ListAllAsync(q, page, ListSizes.Page);

    protected override IEnumerable<PictureValue> Pictures(ProductModel model, ProductModel? stored) =>
        [new("Hero", model.Hero, stored?.Hero), .. PictureValue.Added(model.NewMedia)];
}

[Route("api/manage/brands")]
public class ManageBrandsController(ICrudService<BrandModel> service) : ManageOptionsController<BrandModel>(service, b => b.Title);

[Route("api/manage/features")]
public class ManageFeaturesController(ICrudService<FeatureModel> service)
    : ManageOptionsController<FeatureModel>(service, f => f.Title);

[Route("api/manage/feature-attributes")]
public class ManageFeatureAttributesController(ICrudService<FeatureAttributeModel> service)
    : ManageController<FeatureAttributeModel>(service);

[Route("api/manage/tags")]
public class ManageTagsController(ICrudService<TagModel> service) : ManageOptionsController<TagModel>(service, t => t.Title);

[Route("api/manage/blog-posts")]
public class ManageBlogPostsController(ICrudService<BlogPostModel> service) : ManageController<BlogPostModel>(service)
{
    protected override IEnumerable<PictureValue> Pictures(BlogPostModel model, BlogPostModel? stored) =>
        PictureValue.Added(model.NewMedia);
}

[Route("api/manage/blog-categories")]
public class ManageBlogCategoriesController(ICrudService<BlogCategoryModel> service)
    : ManageOptionsController<BlogCategoryModel>(service, c => c.Title)
{
    protected override IEnumerable<PictureValue> Pictures(BlogCategoryModel model, BlogCategoryModel? stored) =>
        [new("Hero", model.Hero, stored?.Hero)];
}

[Route("api/manage/events")]
public class ManageEventsController(ICrudService<EventModel> service) : ManageController<EventModel>(service)
{
    protected override IEnumerable<PictureValue> Pictures(EventModel model, EventModel? stored) =>
        PictureValue.Added(model.NewMedia);
}

[Route("api/manage/event-locations")]
public class ManageEventLocationsController(ICrudService<EventLocationModel> service)
    : ManageOptionsController<EventLocationModel>(service, l => l.Title);

[Route("api/manage/appointments")]
public class ManageAppointmentsController(ICrudService<AppointmentModel> service) : ManageController<AppointmentModel>(service);

[Route("api/manage/press-releases")]
public class ManagePressReleasesController(ICrudService<PressReleaseModel> service)
    : ManageController<PressReleaseModel>(service)
{
    protected override IEnumerable<PictureValue> Pictures(PressReleaseModel model, PressReleaseModel? stored) =>
        [new("MediaPath", model.MediaPath, stored?.MediaPath)];
}

[Route("api/manage/banners")]
public class ManageBannersController(ICrudService<BannerModel> service) : ManageController<BannerModel>(service)
{
    protected override IEnumerable<PictureValue> Pictures(BannerModel model, BannerModel? stored) =>
        [new("ImagePath", model.ImagePath, stored?.ImagePath)];
}

[Route("api/manage/media")]
public class ManageMediaController(ICrudService<MediaModel> service) : ManageController<MediaModel>(service)
{
    protected override IEnumerable<PictureValue> Pictures(MediaModel model, MediaModel? stored) =>
        [new("MediaPath", model.MediaPath, stored?.MediaPath)];
}
