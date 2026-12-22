using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Common;
using ShopProject.Application.Models;

namespace ShopProject.Api.Controllers;

/// <summary>Everyone can read tags; only shop owners can change them.</summary>
[ApiController, Route("api/tags"), Authorize(Roles = Roles.Owner)]
public class TagsController(ICrudService<TagModel> tags) : ControllerBase
{
    private const int MaxPageSize = 20;

    [HttpGet(Name = "GetTags"), HttpHead, AllowAnonymous]
    public async Task<ActionResult<List<TagModel>>> GetPage(int pageNumber = 1, int pageSize = 10)
    {
        var page = await tags.GetPageAsync(pageNumber, Math.Min(pageSize, MaxPageSize));
        Response.Headers["X-Pagination"] = JsonSerializer.Serialize(new
        {
            totalCount = page.TotalCount,
            pageSize = page.PageSize,
            currentPage = page.Page,
            totalPages = page.TotalPages,
            previousLink = page.HasPrevious ? PageLink(page.Page - 1) : null,
            nextLink = page.HasNext ? PageLink(page.Page + 1) : null
        });
        return page.Items.ToList();

        string? PageLink(int number) => Url.Link("GetTags", new { pageNumber = number, pageSize = page.PageSize });
    }

    [HttpGet("{id:int}", Name = "GetTag"), AllowAnonymous]
    public async Task<ActionResult<TagModel>> Get(int id) =>
        await tags.GetAsync(id) is { } tag ? tag : NotFound();

    [HttpPost]
    public async Task<ActionResult<TagModel>> Post(TagModel tag)
    {
        tag.Id = await tags.AddAsync(tag);
        return CreatedAtRoute("GetTag", new { id = tag.Id }, tag);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TagModel>> Put(int id, TagModel tag)
    {
        tag.Id = id;
        return await tags.UpdateAsync(tag) ? tag : NotFound();
    }

    [HttpPatch("{id:int}")]
    public async Task<ActionResult<TagModel>> Patch(int id, JsonPatchDocument<TagModel> patch)
    {
        if (await tags.GetAsync(id) is not { } tag) return NotFound();

        patch.ApplyTo(tag, error => ModelState.AddModelError(error.Operation?.path ?? "", error.ErrorMessage));
        if (!ModelState.IsValid || !TryValidateModel(tag)) return ValidationProblem(ModelState);

        tag.Id = id;
        return await tags.UpdateAsync(tag) ? tag : NotFound();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) => await tags.RemoveAsync(id) ? NoContent() : NotFound();
}
