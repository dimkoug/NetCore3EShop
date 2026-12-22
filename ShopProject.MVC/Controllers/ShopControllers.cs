using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Application.Ordering;
using ShopProject.Domain.Common;
using ShopProject.MVC.Services;
using ShopProject.MVC.ViewModels;

namespace ShopProject.MVC.Controllers;

public class HomeController(IProductCatalog catalog, ICrudService<FeatureModel> features) : Controller
{
    private const int PageSize = 6;

    public async Task<IActionResult> Index(string q, List<string> selectedItems, int pageNumber = 1)
    {
        var filter = new ProductFilter { Text = q, AttributeTitles = selectedItems };
        ViewBag.Features = (await features.GetAllAsync()).Where(f => f.SelectedCategories.Count > 0).ToList();
        ViewBag.q = q;
        ViewBag.SelectedItems = selectedItems;
        return View(await catalog.SearchAsync(filter, pageNumber, PageSize));
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}

[Authorize(Roles = Roles.Owner)]
public class CmsController : Controller
{
    public IActionResult Index() => View();
}

/// <summary>Orders hold customers' personal details, so unlike other content even the list is for owners only.</summary>
[Authorize(Roles = Roles.Owner)]
public class OrdersController(ICrudService<OrderModel> service) : CrudController<OrderModel>(service);

public class ShoppingCartController(IShoppingCartService cart, CartSession session) : Controller
{
    public async Task<IActionResult> Index() => View(await cart.GetAsync(session.Id));

    public async Task<IActionResult> AddToShoppingCart(int productId, int p = 0)
    {
        try
        {
            await cart.AddAsync(session.Id, productId);
        }
        catch (DomainException e)
        {
            TempData.Alert("danger", e.Message);
            return RedirectToAction("Index", "Home");
        }

        return Done(p, $"Product with id {productId} added to");
    }

    public async Task<IActionResult> RemoveFromShoppingCart(int productId, int p = 0)
    {
        await cart.RemoveOneAsync(session.Id, productId);
        return Done(p, $"Product with id {productId} removed from");
    }

    /// <param name="p">1 when the visitor came from a product page and wants to keep shopping.</param>
    private RedirectToActionResult Done(int p, string message)
    {
        if (p != 1) return RedirectToAction(nameof(Index));
        TempData.AlertHtml("success", $"{message} <a href='{Url.Action(nameof(Index))}'>Shopping cart</a>");
        return RedirectToAction("Index", "Home");
    }
}

[Authorize]
public class CheckoutController(ICheckoutService checkout, CartSession session) : Controller
{
    public IActionResult Index() => View();

    [HttpGet]
    public IActionResult Create() => Form(new OrderModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(OrderModel model)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var id = await checkout.PlaceOrderAsync(session.Id, model);
                TempData.Alert("success", $"Thank you! Your order number is {id}.");
                return RedirectToAction(nameof(Index));
            }
            catch (DomainException e)
            {
                ModelState.AddModelError("", e.Message);
            }
        }

        return Form(model);
    }

    private ViewResult Form(OrderModel model) => View(User.IsInRole(Roles.Owner) ? "ManageCreate" : "Create", model);
}
