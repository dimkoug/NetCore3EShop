using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Domain.Content;

namespace ShopProject.Application.Content;

// Picture fields are only overwritten when a new one was supplied, so that saving an edit form keeps the old picture.

public sealed class AppointmentMapper : ContentMapper<Appointment, AppointmentModel>
{
    public override AppointmentModel ToModel(Appointment e) => new()
    {
        Id = e.Id, Title = e.Title, Description = e.Description, StartDate = e.StartDate,
        Published = e.Published, Deleted = e.Deleted
    };

    protected override void Apply(AppointmentModel m, Appointment e)
    {
        e.Title = m.Title;
        e.Description = m.Description;
        e.StartDate = m.StartDate;
        e.Published = m.Published;
        e.Deleted = m.Deleted;
    }
}

public sealed class BannerMapper : ContentMapper<Banner, BannerModel>
{
    public override BannerModel ToModel(Banner e) => new()
    {
        Id = e.Id, Location = e.Location, Url = e.Url, Order = e.Order, Code = e.Code, ImagePath = e.ImagePath,
        Published = e.Published, Deleted = e.Deleted
    };

    protected override void Apply(BannerModel m, Banner e)
    {
        e.Location = m.Location;
        e.Url = m.Url;
        e.Order = m.Order;
        e.Code = m.Code;
        e.ImagePath = m.ImagePath ?? e.ImagePath;
        e.Published = m.Published;
        e.Deleted = m.Deleted;
    }
}

public sealed class BlogCategoryMapper : ContentMapper<BlogCategory, BlogCategoryModel>
{
    public override BlogCategoryModel ToModel(BlogCategory e) => new()
    {
        Id = e.Id, Title = e.Title, ParentId = e.ParentId, ParentTitle = e.Parent?.Title, Hero = e.Hero,
        Order = e.Order, Published = e.Published, Deleted = e.Deleted
    };

    protected override void Apply(BlogCategoryModel m, BlogCategory e)
    {
        e.Title = m.Title;
        e.ParentId = m.ParentId;
        e.Hero = m.Hero ?? e.Hero;
        e.Order = m.Order;
        e.Published = m.Published;
        e.Deleted = m.Deleted;
    }
}

public sealed class BlogPostMapper(IRepository<BlogCategory> categories, IRepository<Tag> tags)
    : ContentMapper<BlogPost, BlogPostModel>
{
    public override BlogPostModel ToModel(BlogPost e) => new()
    {
        Id = e.Id, Title = e.Title, Description = e.Description, Order = e.Order,
        Published = e.Published, Deleted = e.Deleted,
        SelectedCategories = [.. e.Categories.Select(c => c.Id)],
        SelectedTags = [.. e.Tags.Select(t => t.Id)]
    };

    public override async Task ApplyAsync(BlogPostModel m, BlogPost e, CancellationToken ct)
    {
        e.Title = m.Title;
        e.Description = m.Description;
        e.Order = m.Order;
        e.Published = m.Published;
        e.Deleted = m.Deleted;
        e.Categories.ReplaceWith(await categories.FindManyAsync(m.SelectedCategories, ct));
        e.Tags.ReplaceWith(await tags.FindManyAsync(m.SelectedTags, ct));
        e.Media.AddRange(m.NewMedia.Select(path => new Media { MediaPath = path }));
    }
}

public sealed class EventLocationMapper : ContentMapper<EventLocation, EventLocationModel>
{
    public override EventLocationModel ToModel(EventLocation e) =>
        new() { Id = e.Id, Title = e.Title, Published = e.Published, Deleted = e.Deleted };

    protected override void Apply(EventLocationModel m, EventLocation e)
    {
        e.Title = m.Title;
        e.Published = m.Published;
        e.Deleted = m.Deleted;
    }
}

public sealed class EventMapper(IRepository<Tag> tags) : ContentMapper<Event, EventModel>
{
    public override EventModel ToModel(Event e) => new()
    {
        Id = e.Id, Title = e.Title, Description = e.Description, StartDate = e.StartDate, EndDate = e.EndDate,
        EventLocationId = e.EventLocationId, EventLocationTitle = e.EventLocation?.Title,
        Published = e.Published, Deleted = e.Deleted, SelectedTags = [.. e.Tags.Select(t => t.Id)]
    };

    public override async Task ApplyAsync(EventModel m, Event e, CancellationToken ct)
    {
        e.Title = m.Title;
        e.Description = m.Description;
        e.StartDate = m.StartDate;
        e.EndDate = m.EndDate;
        e.EventLocationId = m.EventLocationId;
        e.Published = m.Published;
        e.Deleted = m.Deleted;
        e.Tags.ReplaceWith(await tags.FindManyAsync(m.SelectedTags, ct));
        e.Media.AddRange(m.NewMedia.Select(path => new Media { MediaPath = path }));
    }
}

public sealed class MediaMapper : ContentMapper<Media, MediaModel>
{
    public override MediaModel ToModel(Media e) =>
        new() { Id = e.Id, MediaPath = e.MediaPath, Published = e.Published, Deleted = e.Deleted };

    protected override void Apply(MediaModel m, Media e)
    {
        e.MediaPath = m.MediaPath;
        e.Published = m.Published;
        e.Deleted = m.Deleted;
    }
}

public sealed class PressReleaseMapper : ContentMapper<PressRelease, PressReleaseModel>
{
    public override PressReleaseModel ToModel(PressRelease e) => new()
    {
        Id = e.Id, Title = e.Title, Description = e.Description, MediaPath = e.MediaPath,
        Published = e.Published, Deleted = e.Deleted
    };

    protected override void Apply(PressReleaseModel m, PressRelease e)
    {
        e.Title = m.Title;
        e.Description = m.Description;
        e.MediaPath = m.MediaPath ?? e.MediaPath;
        e.Published = m.Published;
        e.Deleted = m.Deleted;
    }
}

public sealed class TagMapper : ContentMapper<Tag, TagModel>
{
    public override TagModel ToModel(Tag e) =>
        new() { Id = e.Id, Title = e.Title, Published = e.Published, Deleted = e.Deleted };

    protected override void Apply(TagModel m, Tag e)
    {
        e.Title = m.Title;
        e.Published = m.Published;
        e.Deleted = m.Deleted;
    }
}
