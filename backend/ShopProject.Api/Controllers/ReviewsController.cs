using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Domain.Catalog;

namespace ShopProject.Api.Controllers;

/// <param name="Name">Shown to everybody.</param>
public sealed record WriteReviewRequest(
    [Range(1, 5)] int Stars, [Required, MaxLength(Review.LongestName)] string? Name, [MaxLength(Review.LongestText)] string? Text);

[ApiController, Route("api")]
public class ReviewsController(IProductReviews reviews) : ControllerBase
{
    private const int PageSize = 10;

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    /// <summary>The approved ones, the last one first.</summary>
    [HttpGet("products/{productId:int}/reviews")]
    public Task<PagedResult<PublicReview>> List(int productId, int page = 1) => reviews.ListAsync(productId, page, PageSize);

    /// <summary>The customer's own review of the product, and whether they can write one.</summary>
    [HttpGet("account/reviews/{productId:int}"), Authorize]
    public Task<MyReview> Mine(int productId) => reviews.FindMineAsync(UserId, productId);

    /// <summary>Writes or changes it. The owner has to approve it before others see it.</summary>
    [HttpPut("account/reviews/{productId:int}"), Authorize]
    public async Task<IActionResult> Write(int productId, WriteReviewRequest request)
    {
        await reviews.WriteAsync(UserId, productId, request.Stars, request.Name, request.Text);
        return NoContent();
    }

    [HttpDelete("account/reviews/{productId:int}"), Authorize]
    public async Task<IActionResult> Delete(int productId) => await reviews.RemoveAsync(UserId, productId) ? NoContent() : NotFound();
}
