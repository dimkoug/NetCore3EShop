using ShopProject.Domain.Common;

namespace ShopProject.Domain.Content;

/// <summary>A time slot customers can come by, such as advice from a specialist.</summary>
public class Appointment : ContentEntity
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime StartDate { get; set; }
}

public enum LocationType
{
    TOP = 0,
    BOTTOM = 1,
    LEFT = 2,
    RIGHT = 3
}

/// <summary>An advertisement: a picture or a text (<see cref="Code"/>) with a link.</summary>
public class Banner : ContentEntity
{
    public LocationType Location { get; set; }
    public string? Url { get; set; }
    public int Order { get; set; }
    public string? Code { get; set; }
    public string? ImagePath { get; set; }
    public List<BannerStatistic> Statistics { get; } = [];
}

/// <summary>
/// One view or click of a banner by one visitor. Kept from the original schema; nothing records these yet.
/// </summary>
public class BannerStatistic : Entity
{
    public string? SessionId { get; set; }
    public int BannerId { get; set; }
}

public class BlogCategory : ContentEntity
{
    public string Title { get; set; } = "";
    public string? Hero { get; set; }
    public int Order { get; set; }
    public int? ParentId { get; set; }
    public BlogCategory? Parent { get; set; }
}

public class BlogPost : ContentEntity
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int Order { get; set; }
    public List<BlogCategory> Categories { get; } = [];
    public List<Tag> Tags { get; } = [];
    public List<Media> Media { get; } = [];
}

public class EventLocation : ContentEntity
{
    public string Title { get; set; } = "";
}

public class Event : ContentEntity
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int EventLocationId { get; set; }
    public EventLocation? EventLocation { get; set; }
    public List<Tag> Tags { get; } = [];
    public List<Media> Media { get; } = [];
}

/// <summary>An uploaded picture or document. Products, blog posts and events can share one.</summary>
public class Media : ContentEntity
{
    public string MediaPath { get; set; } = "";
}

public class PressRelease : ContentEntity
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string? MediaPath { get; set; }
}

/// <summary>A label shared by products, blog posts and events.</summary>
public class Tag : ContentEntity
{
    public string Title { get; set; } = "";
}
