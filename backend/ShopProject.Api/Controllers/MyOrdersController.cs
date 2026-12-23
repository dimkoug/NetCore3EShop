using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Common;
using ShopProject.Application.Ordering;

namespace ShopProject.Api.Controllers;

public sealed record ReturnRequest([MaxLength(1000)] string? Reason);

/// <summary>What the signed-in customer has ordered.</summary>
[ApiController, Route("api/account/orders"), Authorize]
public class MyOrdersController(IMyOrders orders) : ControllerBase
{
    private const int PageSize = 10;

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public Task<PagedResult<MyOrderSummary>> List(int page = 1) => orders.ListAsync(UserId, page, PageSize);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MyOrder>> Get(int id) => await orders.FindAsync(UserId, id) is { } order ? order : NotFound();

    /// <summary>Until the order is on its way.</summary>
    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id) => await orders.CancelAsync(UserId, id) ? NoContent() : NotFound();

    /// <summary>Asks the owner to take the whole order back.</summary>
    [HttpPost("{id:int}/return")]
    public async Task<IActionResult> Return(int id, ReturnRequest request) =>
        await orders.RequestReturnAsync(UserId, id, request.Reason) ? NoContent() : NotFound();
}
