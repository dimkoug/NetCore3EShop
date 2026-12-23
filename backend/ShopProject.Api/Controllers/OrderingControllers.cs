using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Application.Ordering;
using ShopProject.Domain.Ordering;

namespace ShopProject.Api.Controllers;

/// <summary>A cart and the id to find it by.</summary>
public sealed record CartResponse : CartModel
{
    public CartResponse(Guid id, CartModel cart) : base(cart) => Id = id;

    public Guid Id { get; }

    /// <summary>Addresses of the pictures, by the id of the product.</summary>
    public IReadOnlyDictionary<int, string> Pictures { get; init; } = new Dictionary<int, string>();
}

/// <param name="CartId">What the visitor collected before signing in, if anything.</param>
public sealed record SavedCartRequest(Guid? CartId);

public sealed record AddToCartRequest(int ProductId, int Quantity = 1);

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

    /// <summary>
    /// To be called after signing in. Adds the visitor's cart to the one saved with the account and answers with that; its
    /// id replaces the visitor's.
    /// </summary>
    [HttpPost("mine"), Authorize]
    public async Task<CartResponse> SignIn(SavedCartRequest request)
    {
        var id = await carts.SignInAsync(request.CartId?.ToString(), User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await Get(Guid.Parse(id));
    }

    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    /// <summary>The cart that was changed. Its id differs from the one asked for if signing in has moved the cart.</summary>
    private Task<CartResponse> ShowAsync(string sessionId) => Get(Guid.Parse(sessionId));

    [HttpGet("{id:guid}")]
    public async Task<CartResponse> Get(Guid id)
    {
        var cart = await carts.GetAsync(id.ToString(), UserId);
        var pictures = await catalog.GetPicturesAsync(cart.Lines.Select(l => l.ProductId));
        return new CartResponse(id, cart) { Pictures = pictures.ToDictionary(p => p.Key, p => ProductSummary.Address(p.Value)) };
    }

    /// <summary>Adds a product, one piece if nothing else is said.</summary>
    [HttpPost("{id:guid}/items")]
    public async Task<CartResponse> Add(Guid id, AddToCartRequest item)
    {
        return await ShowAsync(await carts.AddAsync(id.ToString(), item.ProductId, item.Quantity, UserId));
    }

    /// <summary>Takes a product away, one piece if nothing else is said.</summary>
    [HttpDelete("{id:guid}/items/{productId:int}")]
    public async Task<CartResponse> Remove(Guid id, int productId, int quantity = 1)
    {
        return await ShowAsync(await carts.RemoveAsync(id.ToString(), productId, quantity, UserId));
    }

    [HttpPut("{id:guid}/choices")]
    public async Task<CartResponse> Choose(Guid id, CartChoices choices)
    {
        return await ShowAsync(await carts.ChooseAsync(id.ToString(), choices.Delivery, choices.Payment, choices.UseCredit, UserId));
    }

    /// <summary>Adds a coupon code or voucher.</summary>
    [HttpPost("{id:guid}/codes")]
    public async Task<CartResponse> EnterCode(Guid id, CodeRequest request)
    {
        return await ShowAsync(await carts.EnterCodeAsync(id.ToString(), request.Code, UserId));
    }

    [HttpDelete("{id:guid}/codes/{code}")]
    public async Task<CartResponse> RemoveCode(Guid id, string code)
    {
        return await ShowAsync(await carts.RemoveCodeAsync(id.ToString(), code, UserId));
    }

    /// <summary>Chooses an offer that costs points.</summary>
    [HttpPut("{id:guid}/points/{offerId:int}")]
    public async Task<CartResponse> Redeem(Guid id, int offerId)
    {
        return await ShowAsync(await carts.RedeemAsync(id.ToString(), offerId, true, UserId));
    }

    [HttpDelete("{id:guid}/points/{offerId:int}")]
    public async Task<CartResponse> KeepPoints(Guid id, int offerId)
    {
        return await ShowAsync(await carts.RedeemAsync(id.ToString(), offerId, false, UserId));
    }
}

/// <param name="ExpectedTotal">The total the customer saw. An order at any other price is refused.</param>
/// <param name="ExpectedAmountDue">The same for what is left to pay after credit.</param>
/// <param name="SaveAddress">Keep the address with the account, for the next order.</param>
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
    decimal? ExpectedTotal = null,
    decimal? ExpectedAmountDue = null,
    bool SaveAddress = false);

public sealed record OrderConfirmation(int Id);

[ApiController, Route("api/orders")]
public class OrdersController(ICheckoutService checkout, RequestLimits limits) : ControllerBase
{
    /// <summary>
    /// Orders what is in the cart, at the current prices, and empties it. Without a token it is a guest's order.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<OrderConfirmation>> Place(PlaceOrderRequest r)
    {
        // A customer whose token has expired must not lose the points by ordering as a guest.
        if (Request.Headers.Authorization.Count > 0 && User.Identity is not { IsAuthenticated: true }) return Unauthorized();
        if (User.Identity is not { IsAuthenticated: true }) limits.CheckGuestOrder(r.Email, HttpContext.Connection.RemoteIpAddress);

        var id = await checkout.PlaceOrderAsync(r.CartId.ToString(), new OrderModel
        {
            FirstName = r.FirstName, LastName = r.LastName, Email = r.Email, AddressLine1 = r.AddressLine1,
            AddressLine2 = r.AddressLine2, ZipCode = r.ZipCode, City = r.City, State = r.State, Country = r.Country,
            PhoneNumber = r.PhoneNumber, ExpectedTotal = r.ExpectedTotal, ExpectedAmountDue = r.ExpectedAmountDue, SaveAddress = r.SaveAddress
        }, User.FindFirstValue(ClaimTypes.NameIdentifier));
        return Created((string?)null, new OrderConfirmation(id));
    }
}
