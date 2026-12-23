using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Customers;

namespace ShopProject.Api.Controllers;

/// <summary>What the signed-in customer keeps for later.</summary>
[ApiController, Route("api/account/wishes"), Authorize]
public class WishesController(IWishList wishes) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IEnumerable<ProductSummary>> List() => (await wishes.ListAsync(UserId)).Select(ProductSummary.From);

    [HttpPut("{productId:int}")]
    public async Task<IActionResult> Add(int productId) =>
        await wishes.AddAsync(UserId, User.Identity!.Name!, productId) ? NoContent() : NotFound();

    [HttpDelete("{productId:int}")]
    public async Task<IActionResult> Remove(int productId) => await wishes.RemoveAsync(UserId, productId) ? NoContent() : NotFound();
}
