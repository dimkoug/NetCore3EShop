using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Domain.Common;
using ShopProject.MVC.ViewModels;

namespace ShopProject.MVC.Controllers;

/// <summary>Visitors see the products of a brand, owners the management page.</summary>
public class BrandsController(ICrudService<BrandModel> service, IProductCatalog catalog)
    : CrudController<BrandModel>(service)
{
    public override async Task<IActionResult> Details(int id)
    {
        if (IsOwner) return await base.Details(id);
        if (await Service.GetAsync(id) is not { } brand) return NotFound();
        ViewBag.Products = await catalog.SearchAsync(new ProductFilter { BrandId = id }, PageNumber, ProductsPerPage);
        return View("Detail", brand);
    }
}

/// <summary>Visitors see the products of a category with its filters, owners the management page.</summary>
public class ShopCategoriesController(
    ICrudService<ShopCategoryModel> service, ICategoryMenuService menu, IProductCatalog catalog, IFileStorage storage)
    : CrudController<ShopCategoryModel>(service)
{
    /// <summary>As a tree: each category followed by those below it.</summary>
    public override async Task<IActionResult> Index()
    {
        if (!IsOwner) return await base.Index();
        var models = (await Service.GetAllAsync()).ToDictionary(c => c.Id);
        var tree = (await menu.GetAsync()).SelectMany(c => c.WithAllBelow());
        return View("Manage", tree.Where(c => models.ContainsKey(c.Id)).Select(c => models[c.Id]).ToList());
    }

    public override async Task<IActionResult> Details(int id)
    {
        if (IsOwner) return await base.Details(id);
        if (await Service.GetAsync(id) is not { } category) return NotFound();

        List<string> selected = [.. Request.Query["SelectedItems"]];
        var filter = new ProductFilter { CategoryId = id, AttributeTitles = selected };
        ViewBag.Products = await catalog.SearchAsync(filter, PageNumber, ProductsPerPage);
        ViewBag.SelectedItems = selected;
        return View("Detail", category);
    }

    /// <summary>For category-tree.js, after dragging a category or using its buttons.</summary>
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> Move([FromServices] ICategoryArranger arranger, int id, int? parentId, int[] siblings)
    {
        try
        {
            await arranger.MoveAsync(id, parentId, siblings);
            return NoContent();
        }
        catch (DomainException e)
        {
            return BadRequest(new { message = e.Message });
        }
    }

    protected override async Task PrepareFormAsync(ShopCategoryModel model) =>
        ViewBag.Categories = await OptionsAsync(menu);

    protected override async Task SaveFilesAsync(ShopCategoryModel model, IFormFileCollection files) =>
        model.Hero = await SaveFileAsync(storage, files["file"]);
}

public class FeaturesController(ICrudService<FeatureModel> service, ICategoryMenuService categories)
    : CrudController<FeatureModel>(service)
{
    protected override async Task PrepareFormAsync(FeatureModel model) =>
        ViewBag.SelectedCategories = await OptionsAsync(categories);
}

public class FeatureAttributesController(
    ICrudService<FeatureAttributeModel> service, ICrudService<FeatureModel> features)
    : CrudController<FeatureAttributeModel>(service)
{
    protected override async Task PrepareFormAsync(FeatureAttributeModel model) =>
        ViewBag.Features = await OptionsAsync(features);
}

/// <summary>Products, and the feature values attached to them.</summary>
public class ProductsController(
    ICrudService<ProductModel> service,
    IProductCatalog catalog,
    IProductAttributeService productAttributes,
    ICrudService<BrandModel> brands,
    ICategoryMenuService categories,
    ICrudService<TagModel> tags,
    ICrudService<FeatureModel> features,
    ICrudService<FeatureAttributeModel> attributes,
    IFileStorage storage) : CrudController<ProductModel>(service)
{
    /// <summary>There can be too many products for one page, so owners get pages and a search.</summary>
    public override async Task<IActionResult> Index()
    {
        if (!IsOwner) return await base.Index();
        string q = Request.Query["q"];
        ViewBag.q = q;
        return View("Manage", await catalog.ListAllAsync(q, PageNumber, Pager.OwnerRows));
    }

    public override async Task<IActionResult> Details(int id)
    {
        if (IsOwner) return await base.Details(id);
        return await catalog.FindVisibleAsync(id) is { } product ? View("Detail", product) : NotFound();
    }

    /// <summary>The products that a form offers while the owner types a title (picker.js).</summary>
    [HttpGet, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> Options(string q) =>
        Json((await catalog.ListAllAsync(q, 1, Picker.Results)).Items.Select(p => new { p.Id, p.Title }));

    protected override async Task PrepareFormAsync(ProductModel model)
    {
        ViewBag.ProductTitles = await catalog.GetTitlesAsync(model.ParentId is { } parentId ? [parentId] : []);
        ViewBag.Brands = await OptionsAsync(brands);
        ViewBag.SelectedCategories = await OptionsAsync(categories, lowestOnly: true);
        ViewBag.SelectedTags = await OptionsAsync(tags);
    }

    protected override async Task SaveFilesAsync(ProductModel model, IFormFileCollection files)
    {
        model.Hero = await SaveFileAsync(storage, files["file"]);
        model.NewMedia = await SaveFilesAsync(storage, files.GetFiles("files"));
    }

    [HttpGet, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> AddProductAttribute(int productId)
    {
        if (await Service.GetAsync(productId) is null) return NotFound();
        return await AttributeFormAsync(new ProductAttributeModel { ProductId = productId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> AddProductAttribute(ProductAttributeModel model)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await productAttributes.AddAsync(model.ProductId, model.FeatureAttributeId);
                return RedirectToAction(nameof(Edit), new { id = model.ProductId });
            }
            catch (DomainException e)
            {
                ModelState.AddModelError("", e.Message);
            }
        }

        return await AttributeFormAsync(model);
    }

    [HttpGet, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> DeleteAttribute(int productId, int featureAttributeId)
    {
        var product = await Service.GetAsync(productId);
        var attribute = product?.Attributes.Find(a => a.FeatureAttributeId == featureAttributeId);
        return attribute is null ? NotFound() : View(attribute);
    }

    [HttpPost, ActionName(nameof(DeleteAttribute)), ValidateAntiForgeryToken, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> DeleteAttributeConfirmed(int productId, int featureAttributeId)
    {
        await productAttributes.RemoveAsync(productId, featureAttributeId);
        return RedirectToAction(nameof(Edit), new { id = productId });
    }

    /// <summary>Features of a shop category, for the dependent select boxes of the attribute form.</summary>
    public async Task<IActionResult> GetFeature(int id) =>
        Json((await features.GetAllAsync()).Where(f => f.SelectedCategories.Contains(id)).Select(f => new { f.Id, f.Title }));

    public async Task<IActionResult> GetFeatureAttribute(int id) =>
        Json((await attributes.GetAllPlainAsync()).Where(a => a.FeatureId == id).Select(a => new { a.Id, a.Title }));

    private async Task<IActionResult> AttributeFormAsync(ProductAttributeModel model)
    {
        ViewBag.Categories = await OptionsAsync(categories);
        ViewBag.Features = await OptionsAsync(features);
        ViewBag.Attributes = await OptionsAsync(attributes);
        return View(nameof(AddProductAttribute), model);
    }
}
