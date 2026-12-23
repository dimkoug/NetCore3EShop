using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Application.Models;

namespace ShopProject.Api.Controllers.Manage;

/// <param name="Lowest">No category is below it, so it can have products.</param>
public sealed record CategoryOption(int Id, string Title, bool Lowest);

public sealed record CategoryNode(int Id, string Title, bool Published, bool Deleted, IReadOnlyList<CategoryNode> Children);

public sealed class MoveRequest
{
    public int? ParentId { get; set; }

    /// <summary>All categories that are then directly below the parent, in their new order.</summary>
    public List<int> Siblings { get; set; } = [];
}

[Route("api/manage/shop-categories")]
public class ManageCategoriesController(ICrudService<ShopCategoryModel> service, ICategoryMenuService menu)
    : ManageController<ShopCategoryModel>(service)
{
    /// <summary>In tree order: each category followed by those below it.</summary>
    [HttpGet("options")]
    public async Task<IEnumerable<CategoryOption>> Options() =>
        (await menu.GetAllAsync()).SelectMany(c => c.WithAllBelow())
            .Select(c => new CategoryOption(c.Id, c.Title, c.Children.Count == 0));

    [HttpGet("tree")]
    public async Task<IReadOnlyList<CategoryNode>> Tree()
    {
        var all = (await Service.GetAllPlainAsync()).ToDictionary(c => c.Id);
        return Build(await menu.GetAllAsync());

        List<CategoryNode> Build(IReadOnlyList<CategoryMenuItem> items) =>
            [.. items.Where(c => all.ContainsKey(c.Id)).Select(c =>
                new CategoryNode(c.Id, c.Title, all[c.Id].Published, all[c.Id].Deleted, Build(c.Children)))];
    }

    [HttpPost("{id:int}/move")]
    public async Task<IActionResult> Move(int id, MoveRequest request, [FromServices] ICategoryArranger arranger)
    {
        await arranger.MoveAsync(id, request.ParentId, request.Siblings);
        return NoContent();
    }

    protected override IEnumerable<PictureValue> Pictures(ShopCategoryModel model, ShopCategoryModel? stored) =>
        [new("Hero", model.Hero, stored?.Hero)];
}
