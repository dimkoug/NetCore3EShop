using ShopProject.Domain.Common;

namespace ShopProject.Domain.Content;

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

public class Banner : ContentEntity
{
    public LocationType Location { get; set; }
    public string? Url { get; set; }
    public int Order { get; set; }
    public string? Code { get; set; }
    public string? ImagePath { get; set; }
    public List<BannerStatistic> Statistics { get; } = [];
}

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

public class Tag : ContentEntity
{
    public string Title { get; set; } = "";
}
