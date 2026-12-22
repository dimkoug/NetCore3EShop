using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ShopProject.Application.Common;
using ShopProject.Domain.Content;

namespace ShopProject.Application.Models;

public class AppointmentModel : IModel
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    [Required] public string Description { get; set; } = "";
    [Required, DisplayName("Starts at")] public DateTime StartDate { get; set; } = DateTime.Today;
    public bool Published { get; set; }
    public bool Deleted { get; set; }
}

public class BannerModel : IModel
{
    public int Id { get; set; }
    [EnumDataType(typeof(LocationType))]
    public LocationType Location { get; set; }
    public string? Url { get; set; }
    public int Order { get; set; }
    public string? Code { get; set; }
    public string? ImagePath { get; set; }
    public bool Published { get; set; }
    public bool Deleted { get; set; }
}

public class BlogCategoryModel : IModel
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    [DisplayName("Parent")] public int? ParentId { get; set; }
    [DisplayName("Parent")] public string? ParentTitle { get; set; }
    public string? Hero { get; set; }
    public int Order { get; set; }
    public bool Published { get; set; }
    public bool Deleted { get; set; }
}

public class BlogPostModel : IModel
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    [Required] public string Description { get; set; } = "";
    public int Order { get; set; }
    public bool Published { get; set; }
    public bool Deleted { get; set; }
    [DisplayName("Categories")] public List<int> SelectedCategories { get; set; } = [];
    [DisplayName("Tags")] public List<int> SelectedTags { get; set; } = [];
    public List<string> NewMedia { get; set; } = [];
}

public class EventLocationModel : IModel
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    public bool Published { get; set; }
    public bool Deleted { get; set; }
}

public class EventModel : IModel, IValidatableObject
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    [DisplayName("Location"), Range(1, int.MaxValue, ErrorMessage = "Select a location.")] public int EventLocationId { get; set; }
    [DisplayName("Location")] public string? EventLocationTitle { get; set; }
    [Required] public string Description { get; set; } = "";
    [Required, DisplayName("Starts at")] public DateTime StartDate { get; set; } = DateTime.Today;
    [Required, DisplayName("Ends at")] public DateTime EndDate { get; set; } = DateTime.Today;
    public bool Published { get; set; }
    public bool Deleted { get; set; }
    [DisplayName("Tags")] public List<int> SelectedTags { get; set; } = [];
    public List<string> NewMedia { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndDate < StartDate)
            yield return new ValidationResult("An event cannot end before it starts.", [nameof(EndDate)]);
    }
}

public class MediaModel : IModel
{
    public int Id { get; set; }
    [Required] public string MediaPath { get; set; } = "";
    public bool Published { get; set; }
    public bool Deleted { get; set; }
}

public class PressReleaseModel : IModel
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    [Required] public string Description { get; set; } = "";
    public string? MediaPath { get; set; }
    public bool Published { get; set; }
    public bool Deleted { get; set; }
}

public class TagModel : IModel
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    public bool Published { get; set; }
    public bool Deleted { get; set; }
}
