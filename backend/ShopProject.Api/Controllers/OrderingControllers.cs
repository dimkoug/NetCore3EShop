using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Catalog;
using ShopProject.Application.Models;
using ShopProject.Application.Ordering;
using ShopProject.Domain.Common;

namespace ShopProject.Api.Controllers;

public sealed record CartResponse(Guid Id, IReadOnlyList<CartLineModel> Lines, decimal Total);

public sealed record AddToCartRequest(int ProductId);

/// <summary>
/// Carts need no account. The random id is what gives access to one, so the visitor's browser keeps it to itself.
/// </summary>
[ApiController, Route("api/carts")]
public class CartsController(IShoppingCartService carts, IProductCatalog catalog) : ControllerBase
{
    /// <summary>Hands out an id. Nothing is stored until a product is added.</summary>
    [HttpPost]
    public ActionResult<CartResponse> Create()
    {
        var id = Guid.NewGuid();
        return CreatedAtAction(nameof(Get), new { id }, new CartResponse(id, [], 0));
    }

    [HttpGet("{id:guid}")]
    public async Task<CartResponse> Get(Guid id)
    {
        var cart = await carts.GetAsync(id.ToString());
        return new(id, cart.Lines, cart.Total);
    }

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
}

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
    string? PhoneNumber = null);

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
            PhoneNumber = r.PhoneNumber
        });
        return Created((string?)null, new OrderConfirmation(id));
    }
}
