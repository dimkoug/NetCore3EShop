using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Catalog;
using ShopProject.Application.Models;
using ShopProject.Application.Ordering;
using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;

namespace ShopProject.Api.Controllers;

/// <summary>A cart and the id to find it by.</summary>
public sealed record CartResponse : CartModel
{
    public CartResponse(Guid id, CartModel cart) : base(cart) => Id = id;

    public Guid Id { get; }
}

public sealed record AddToCartRequest(int ProductId);

public sealed record CartChoices(DeliveryMethod Delivery, PaymentMethod Payment, bool UseCredit = false);

public sealed record CodeRequest([Required, StringLength(50)] string Code);

/// <summary>
/// Carts need no account. The random id is what gives access to one, so the visitor's browser keeps it to itself.
/// Requests of a signed-in customer also get the offers for that customer.
/// </summary>
[ApiController, Route("api/carts")]
public class CartsController(IShoppingCartService carts, IProductCatalog catalog) : ControllerBase
{
    /// <summary>Hands out an id. Nothing is stored until a product is added.</summary>
    [HttpPost]
    public ActionResult<CartResponse> Create()
    {
        var id = Guid.NewGuid();
        return CreatedAtAction(nameof(Get), new { id }, new CartResponse(id, new CartModel([])));
    }

    [HttpGet("{id:guid}")]
    public async Task<CartResponse> Get(Guid id) =>
        new(id, await carts.GetAsync(id.ToString(), User.FindFirstValue(ClaimTypes.NameIdentifier)));

    /// <summary>Adds one piece of a product.</summary>
    [HttpPost("{id:guid}/items")]
    public async Task<CartResponse> Add(Guid id, AddToCartRequest item)
    {
        if (await catalog.FindVisibleAsync(item.ProductId) is null)
            throw new DomainException("This product no longer exists.");
        await carts.AddAsync(id.ToString(), item.ProductId);
        return await Get(id);
    }

    /// <summary>Takes one piece of a product away.</summary>
    [HttpDelete("{id:guid}/items/{productId:int}")]
    public async Task<CartResponse> RemoveOne(Guid id, int productId)
    {
        await carts.RemoveOneAsync(id.ToString(), productId);
        return await Get(id);
    }

    [HttpPut("{id:guid}/choices")]
    public async Task<CartResponse> Choose(Guid id, CartChoices choices)
    {
        await carts.ChooseAsync(id.ToString(), choices.Delivery, choices.Payment, choices.UseCredit);
        return await Get(id);
    }

    /// <summary>Adds a coupon code or voucher.</summary>
    [HttpPost("{id:guid}/codes")]
    public async Task<CartResponse> EnterCode(Guid id, CodeRequest request)
    {
        await carts.EnterCodeAsync(id.ToString(), request.Code);
        return await Get(id);
    }

    [HttpDelete("{id:guid}/codes/{code}")]
    public async Task<CartResponse> RemoveCode(Guid id, string code)
    {
        await carts.RemoveCodeAsync(id.ToString(), code);
        return await Get(id);
    }

    /// <summary>Chooses an offer that costs points.</summary>
    [HttpPut("{id:guid}/points/{offerId:int}")]
    public async Task<CartResponse> Redeem(Guid id, int offerId)
    {
        await carts.RedeemAsync(id.ToString(), offerId, true);
        return await Get(id);
    }

    [HttpDelete("{id:guid}/points/{offerId:int}")]
    public async Task<CartResponse> KeepPoints(Guid id, int offerId)
    {
        await carts.RedeemAsync(id.ToString(), offerId, false);
        return await Get(id);
    }
}

/// <param name="ExpectedTotal">The total the customer saw. An order at any other price is refused.</param>
public sealed record PlaceOrderRequest(
    Guid CartId,
    [Required] string FirstName,
    [Required] string LastName,
    [Required, EmailAddress] string Email,
    [Required] string AddressLine1,
    [Required] string ZipCode,
    [Required] string City,
    [Required] string Country,
    string? AddressLine2 = null,
    string? State = null,
    string? PhoneNumber = null,
    decimal? ExpectedTotal = null);

public sealed record OrderConfirmation(int Id);

[ApiController, Route("api/orders"), Authorize]
public class OrdersController(ICheckoutService checkout) : ControllerBase
{
    /// <summary>Orders what is in the cart, at the current prices, and empties it.</summary>
    [HttpPost]
    public async Task<ActionResult<OrderConfirmation>> Place(PlaceOrderRequest r)
    {
        var id = await checkout.PlaceOrderAsync(r.CartId.ToString(), new OrderModel
        {
            FirstName = r.FirstName, LastName = r.LastName, Email = r.Email, AddressLine1 = r.AddressLine1,
            AddressLine2 = r.AddressLine2, ZipCode = r.ZipCode, City = r.City, State = r.State, Country = r.Country,
            PhoneNumber = r.PhoneNumber, ExpectedTotal = r.ExpectedTotal
        }, User.FindFirstValue(ClaimTypes.NameIdentifier));
        return Created((string?)null, new OrderConfirmation(id));
    }
}
