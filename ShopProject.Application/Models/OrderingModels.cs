using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ShopProject.Application.Common;

namespace ShopProject.Application.Models;

public class OrderModel : IModel
{
    public int Id { get; set; }
    [Required, DisplayName("First name")] public string FirstName { get; set; } = "";
    [Required, DisplayName("Last name")] public string LastName { get; set; } = "";
    [Required, DisplayName("Address")] public string AddressLine1 { get; set; } = "";
    [DisplayName("Address line 2")] public string? AddressLine2 { get; set; }
    [Required, DisplayName("Zip code")] public string ZipCode { get; set; } = "";
    [Required] public string City { get; set; } = "";
    [Required, EmailAddress] public string Email { get; set; } = "";
    public string? State { get; set; }
    [DisplayName("Phone number")] public string? PhoneNumber { get; set; }
    [Required] public string Country { get; set; } = "";
    [DisplayName("Total")] public decimal OrderTotal { get; set; }
    [DisplayName("Placed at (UTC)")] public DateTime OrderPlaced { get; set; } = DateTime.UtcNow;
}

public class OfferModel : IModel
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    [Required] public string Description { get; set; } = "";
    [Required, DisplayName("Starts at")] public DateTime StartDate { get; set; } = DateTime.Today;
    [Required, DisplayName("Ends at")] public DateTime EndDate { get; set; } = DateTime.Today;
    public bool Published { get; set; }
    public bool Deleted { get; set; }
}

public sealed record CartModel(IReadOnlyList<CartLineModel> Lines)
{
    public decimal Total => Lines.Sum(l => l.Subtotal);
}

public sealed record CartLineModel(int ProductId, string Title, decimal Price, int Quantity)
{
    public decimal Subtotal => Price * Quantity;
}
