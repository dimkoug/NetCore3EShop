using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Domain.Common;

namespace ShopProject.MVC.Controllers;

/// <summary>
/// List, details, create, edit and delete for one kind of item. Owners get the management views, everyone else the
/// public ones; every change is reserved for owners.
/// </summary>
public abstract class CrudController<TModel>(ICrudService<TModel> service) : Controller
    where TModel : class, IModel, new()
{
    protected ICrudService<TModel> Service => service;

    protected const int ProductsPerPage = 12;

    /// <summary>From ?pageNumber=2. Anything that is not a number counts as the first page.</summary>
    protected int PageNumber => int.TryParse(Request.Query["pageNumber"], out var number) ? number : 1;

    protected bool IsOwner => User.IsInRole(Roles.Owner);

    /// <summary>Fills the select lists of the create and edit forms.</summary>
    protected virtual Task PrepareFormAsync(TModel model) => Task.CompletedTask;

    /// <summary>Stores posted files and records their names in the model.</summary>
    protected virtual Task SaveFilesAsync(TModel model, IFormFileCollection files) => Task.CompletedTask;

    /// <summary>The public pages show nothing yet, so they do not load anything either.</summary>
    public virtual async Task<IActionResult> Index() =>
        IsOwner ? View("Manage", await service.GetAllAsync()) : View("Index");

    public virtual async Task<IActionResult> Details(int id) =>
        await service.GetAsync(id) is { } model ? View(IsOwner ? "ManageDetail" : "Detail", model) : NotFound();

    /// <summary>Query values such as ?ParentId=3 preselect the matching fields.</summary>
    [HttpGet, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> Create([FromQuery] TModel model)
    {
        ModelState.Clear();
        await PrepareFormAsync(model);
        return View(model);
    }

    [HttpPost, ActionName(nameof(Create)), ValidateAntiForgeryToken, Authorize(Roles = Roles.Owner)]
    public Task<IActionResult> CreatePost([FromForm] TModel model) => SaveAsync(model, nameof(Create), async () =>
    {
        model.Id = await service.AddAsync(model);
        return true;
    });

    [HttpGet, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> Edit(int id)
    {
        if (await service.GetAsync(id) is not { } model) return NotFound();
        await PrepareFormAsync(model);
        return View(model);
    }

    [HttpPost, ActionName(nameof(Edit)), ValidateAntiForgeryToken, Authorize(Roles = Roles.Owner)]
    public Task<IActionResult> EditPost([FromRoute] int id, [FromForm] TModel model)
    {
        model.Id = id;
        return SaveAsync(model, nameof(Edit), () => service.UpdateAsync(model));
    }

    [HttpGet, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> Delete(int id) =>
        await service.GetAsync(id) is { } model ? View(model) : NotFound();

    [HttpPost, ActionName(nameof(Delete)), ValidateAntiForgeryToken, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        try
        {
            return await service.RemoveAsync(id) ? RedirectToAction(nameof(Index)) : NotFound();
        }
        catch (DomainException e)
        {
            TempData.Alert("danger", e.Message);
            return RedirectToAction(nameof(Index));
        }
    }

    private async Task<IActionResult> SaveAsync(TModel model, string view, Func<Task<bool>> save)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await SaveFilesAsync(model, Request.Form.Files);
                return await save() ? RedirectAfterSave(model.Id) : NotFound();
            }
            catch (DomainException e)
            {
                ModelState.AddModelError("", e.Message);
            }
        }

        await PrepareFormAsync(model);
        return View(view, model);
    }

    private RedirectToActionResult RedirectAfterSave(int id)
    {
        if (Request.Form.ContainsKey("continue")) return RedirectToAction(nameof(Edit), new { id });
        return RedirectToAction(Request.Form.ContainsKey("new") ? nameof(Create) : nameof(Index));
    }

    /// <summary>The asp-for of the select box decides what is selected.</summary>
    protected static async Task<SelectList> OptionsAsync<T>(ICrudService<T> source) where T : class, IModel =>
        new(await source.GetAllPlainAsync(), "Id", "Title");

    /// <summary>Each category followed by those below it, in the order the owner chose.</summary>
    protected static async Task<SelectList> OptionsAsync(ICategoryMenuService menu, bool lowestOnly = false) =>
        new((await menu.GetAsync()).SelectMany(c => c.WithAllBelow()).Where(c => !lowestOnly || c.Children.Count == 0), "Id", "Title");

    protected static async Task<string> SaveFileAsync(IFileStorage storage, IFormFile file)
    {
        if (file is null || file.Length == 0) return null;
        await using var content = file.OpenReadStream();
        return await storage.SaveAsync(content, file.FileName);
    }

    protected static async Task<List<string>> SaveFilesAsync(IFileStorage storage, IEnumerable<IFormFile> files)
    {
        var names = new List<string>();
        foreach (var file in files)
            if (await SaveFileAsync(storage, file) is { } name) names.Add(name);
        return names;
    }
}
