using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;

namespace ShopProject.Api.Controllers.Manage;

/// <summary>Customers write reviews; the owner decides which of them the public sees.</summary>
[ApiController, Route("api/manage/reviews"), Authorize(Roles = Roles.Owner)]
public class ManageReviewsController(ICrudService<ReviewModel> reviews, IOwnerList<ReviewModel> list) : ControllerBase
{
    /// <summary>Those that wait for a decision come first.</summary>
    /// <param name="q">A part of the product's title.</param>
    [HttpGet]
    public Task<PagedResult<ReviewModel>> List(int page = 1, string? q = null) => list.SearchAsync(q, page, ListSizes.Page);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ReviewModel>> Get(int id) => await reviews.GetAsync(id) is { } model ? model : NotFound();

    /// <summary>Changes the status. Refused if the review is no longer the one in the request.</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Put(int id, ReviewModel model)
    {
        model.Id = id;
        return await reviews.UpdateAsync(model) ? NoContent() : NotFound();
    }
}
