using System.ComponentModel.DataAnnotations;
using ShopProject.Application.Common;
using ShopProject.Domain.Catalog;

namespace ShopProject.Application.Models;

/// <summary>A review for the owner, who changes only the status. The rest says which text the decision is about.</summary>
public class ReviewModel : IModel
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string? ProductTitle { get; set; }
    public string? Name { get; set; }
    public int Stars { get; set; }
    public string? Text { get; set; }
    public DateTime WrittenAt { get; set; }
    [Required, EnumDataType(typeof(ReviewStatus))] public ReviewStatus? Status { get; set; }
}
