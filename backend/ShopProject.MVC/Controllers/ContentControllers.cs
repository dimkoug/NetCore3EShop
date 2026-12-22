using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;

namespace ShopProject.MVC.Controllers;

// Simple content. Everything comes from CrudController; only select lists and uploads are added here.
public class AppointmentsController(ICrudService<AppointmentModel> service) : CrudController<AppointmentModel>(service);

public class EventLocationsController(ICrudService<EventLocationModel> service)
    : CrudController<EventLocationModel>(service);

public class MediaController(ICrudService<MediaModel> service) : CrudController<MediaModel>(service);

public class OffersController(ICrudService<OfferModel> service) : CrudController<OfferModel>(service);

public class TagsController(ICrudService<TagModel> service) : CrudController<TagModel>(service);

public class BannersController(ICrudService<BannerModel> service, IFileStorage storage)
    : CrudController<BannerModel>(service)
{
    protected override async Task SaveFilesAsync(BannerModel model, IFormFileCollection files) =>
        model.ImagePath = await SaveFileAsync(storage, files["file"]);
}

public class PressReleasesController(ICrudService<PressReleaseModel> service, IFileStorage storage)
    : CrudController<PressReleaseModel>(service)
{
    protected override async Task SaveFilesAsync(PressReleaseModel model, IFormFileCollection files) =>
        model.MediaPath = await SaveFileAsync(storage, files["file"]);
}

public class BlogCategoriesController(ICrudService<BlogCategoryModel> service, IFileStorage storage)
    : CrudController<BlogCategoryModel>(service)
{
    protected override async Task PrepareFormAsync(BlogCategoryModel model) =>
        ViewBag.Categories = await OptionsAsync(Service);

    protected override async Task SaveFilesAsync(BlogCategoryModel model, IFormFileCollection files) =>
        model.Hero = await SaveFileAsync(storage, files["file"]);
}

public class BlogPostsController(
    ICrudService<BlogPostModel> service,
    ICrudService<BlogCategoryModel> categories,
    ICrudService<TagModel> tags,
    IFileStorage storage) : CrudController<BlogPostModel>(service)
{
    protected override async Task PrepareFormAsync(BlogPostModel model)
    {
        ViewBag.SelectedCategories = await OptionsAsync(categories);
        ViewBag.SelectedTags = await OptionsAsync(tags);
    }

    protected override async Task SaveFilesAsync(BlogPostModel model, IFormFileCollection files) =>
        model.NewMedia = await SaveFilesAsync(storage, files.GetFiles("files"));
}

public class EventsController(
    ICrudService<EventModel> service,
    ICrudService<EventLocationModel> locations,
    ICrudService<TagModel> tags,
    IFileStorage storage) : CrudController<EventModel>(service)
{
    protected override async Task PrepareFormAsync(EventModel model)
    {
        ViewBag.EventLocations = await OptionsAsync(locations);
        ViewBag.SelectedTags = await OptionsAsync(tags);
    }

    protected override async Task SaveFilesAsync(EventModel model, IFormFileCollection files) =>
        model.NewMedia = await SaveFilesAsync(storage, files.GetFiles("files"));
}
