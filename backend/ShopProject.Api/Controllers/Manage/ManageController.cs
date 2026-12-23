using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;

namespace ShopProject.Api.Controllers.Manage;

/// <summary>How long the lists of the management area are.</summary>
public static class ListSizes
{
    public const int Page = 50;

    /// <summary>The most that a lookup by text answers with.</summary>
    public const int Options = 20;
}

public sealed record CreatedItem(int Id);

/// <summary>An entry of a select box.</summary>
public sealed record Option(int Id, string Title);

/// <param name="Value">What the request wants to save.</param>
/// <param name="Stored">What is saved now.</param>
public sealed record PictureValue(string Field, string? Value, string? Stored = null)
{
    public static IEnumerable<PictureValue> Added(IEnumerable<string> names) =>
        names.Select(name => new PictureValue("NewMedia", name ?? ""));
}

/// <summary>List, read, add, change and remove for one kind of item, for owners only.</summary>
[ApiController, Authorize(Roles = Roles.Owner)]
public abstract class ManageController<TModel>(ICrudService<TModel> service) : ControllerBase
    where TModel : class, IModel
{
    protected ICrudService<TModel> Service => service;

    /// <param name="q">Only some lists can be searched.</param>
    [HttpGet]
    public Task<PagedResult<TModel>> List(int page = 1, string? q = null) => PageAsync(page, q);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TModel>> Get(int id) =>
        await service.GetAsync(id) is { } model ? model : NotFound();

    [HttpPost]
    public async Task<ActionResult<CreatedItem>> Post(TModel model, [FromServices] IFileStorage files)
    {
        if (!CheckPictures(files, model, null)) return ValidationProblem(ModelState);

        var id = await service.AddAsync(model);
        return CreatedAtAction(nameof(Get), new { id }, new CreatedItem(id));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Put(int id, TModel model, [FromServices] IFileStorage files)
    {
        if (await service.GetAsync(id) is not { } stored) return NotFound();
        if (!CheckPictures(files, model, stored)) return ValidationProblem(ModelState);

        model.Id = id;
        return await service.UpdateAsync(model) ? NoContent() : NotFound();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) => await service.RemoveAsync(id) ? NoContent() : NotFound();

    protected virtual Task<PagedResult<TModel>> PageAsync(int page, string? q) => service.GetPageAsync(page, ListSizes.Page);

    protected virtual IEnumerable<PictureValue> Pictures(TModel model, TModel? stored) => [];

    /// <summary>Otherwise any path or address could be saved, and the shop would show it as a picture.</summary>
    private bool CheckPictures(IFileStorage files, TModel model, TModel? stored)
    {
        foreach (var picture in Pictures(model, stored))
        {
            // An empty text takes the stored picture away.
            if (picture.Value is not { } name || name == picture.Stored || (name == "" && picture.Stored is not null)) continue;
            if (!files.Exists(name))
                ModelState.TryAddModelError(picture.Field, "Upload the picture first.");
        }
        return ModelState.IsValid;
    }
}

/// <summary>A section whose items other forms let the owner choose from a select box.</summary>
public abstract class ManageOptionsController<TModel>(ICrudService<TModel> service, Func<TModel, string> title)
    : ManageController<TModel>(service)
    where TModel : class, IModel
{
    [HttpGet("options")]
    public async Task<IEnumerable<Option>> Options() =>
        (await Service.GetAllPlainAsync()).Select(item => new Option(item.Id, title(item)));
}
