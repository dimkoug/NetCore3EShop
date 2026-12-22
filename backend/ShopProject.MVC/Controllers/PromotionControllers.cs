using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Application.Customers;
using ShopProject.Application.Models;
using ShopProject.Application.Promotions;
using ShopProject.Domain.Common;
using ShopProject.Domain.Promotions;
using ShopProject.MVC.ViewModels;

namespace ShopProject.MVC.Controllers;

public class OffersController(
    ICrudService<OfferModel> service,
    IVoucherService vouchers,
    IProductCatalog catalog,
    ICrudService<ShopCategoryModel> categories,
    ICrudService<BrandModel> brands,
    ICrudService<TagModel> tags,
    IOwnerList<CustomerModel> customers) : CrudController<OfferModel>(service)
{
    public override async Task<IActionResult> Details(int id)
    {
        if (IsOwner) ViewBag.Vouchers = await vouchers.ListAsync(id);
        return await base.Details(id);
    }

    /// <summary>Every kind of offer, each as a link to a form that is already filled in.</summary>
    [HttpGet, Authorize(Roles = Roles.Owner)]
    public IActionResult Templates() => View(OfferTemplates.Groups);

    /// <summary>Makes single-use codes.</summary>
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> CreateVouchers(int id, int count)
    {
        try
        {
            await vouchers.CreateAsync(id, count);
            TempData.Alert("success", count == 1 ? "1 voucher is ready." : $"{count} vouchers are ready.");
        }
        catch (DomainException e)
        {
            TempData.Alert("danger", e.Message);
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    protected override async Task PrepareFormAsync(OfferModel model)
    {
        // Special prices per product have no form, so they cannot be chosen for a new offer.
        ViewBag.Types = Options(OfferText.Types.Where(t => t.Key != OfferType.SpecialPrices || model.Type == t.Key));
        ViewBag.ProductTitles = await catalog.GetTitlesAsync(model.RequiredProducts.Concat(model.RewardedProducts));
        ViewBag.Categories = await OptionsAsync(categories);
        ViewBag.Brands = await OptionsAsync(brands);
        ViewBag.Tags = await OptionsAsync(tags);
        ViewBag.CustomerEmails = (await customers.FindManyAsync(model.CustomerIds)).ToDictionary(c => c.Id, c => c.Email);
        ViewBag.ToDo = OfferTemplates.Groups.SelectMany(g => g.Templates)
            .FirstOrDefault(t => t.Title == Request.Query["template"])?.ToDo;
    }

    internal static SelectList Options<T>(IEnumerable<KeyValuePair<T, string>> texts) => new(texts, "Key", "Value");
}

/// <summary>Customers register themselves; the owner looks after their groups and benefits.</summary>
[Authorize(Roles = Roles.Owner)]
public class CustomersController(ICrudService<CustomerModel> customers, IOwnerList<CustomerModel> list) : Controller
{
    public async Task<IActionResult> Index(string q, int pageNumber = 1)
    {
        ViewBag.q = q;
        return View(await list.SearchAsync(q, pageNumber, Pager.OwnerRows));
    }

    /// <summary>The customers that a form offers while the owner types an email address (picker.js).</summary>
    [HttpGet]
    public async Task<IActionResult> Options(string q) =>
        Json((await list.SearchAsync(q, 1, Picker.Results)).Items.Select(c => new { c.Id, Title = c.Email }));

    [HttpGet]
    public async Task<IActionResult> Edit(int id) =>
        await customers.GetAsync(id) is { } model ? View(model) : NotFound();

    [HttpPost, ActionName(nameof(Edit)), ValidateAntiForgeryToken]
    public async Task<IActionResult> EditPost([FromRoute] int id, [FromForm] CustomerModel model)
    {
        model.Id = id;
        if (ModelState.IsValid)
        {
            try
            {
                return await customers.UpdateAsync(model) ? RedirectToAction(nameof(Index)) : NotFound();
            }
            catch (DomainException e)
            {
                ModelState.AddModelError("", e.Message);
            }
        }

        // The balance is only shown, so it was not posted.
        if (await customers.GetAsync(id) is not { } current) return NotFound();
        (model.Email, model.Points, model.Credit) = (current.Email, current.Points, current.Credit);
        return View(model);
    }
}
