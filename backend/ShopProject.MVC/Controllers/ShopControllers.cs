using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Application.Customers;
using ShopProject.Application.Models;
using ShopProject.Application.Ordering;
using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;
using ShopProject.MVC.Services;

namespace ShopProject.MVC.Controllers;

/// <summary>The product list with search, filters and pages.</summary>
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
}

[Authorize(Roles = Roles.Owner)]
public class CmsController : Controller
{
    public IActionResult Index() => View();
}

/// <summary>Orders hold customers' personal details, so unlike other content even the list is for owners only.</summary>
[Authorize(Roles = Roles.Owner)]
public class OrdersController(ICrudService<OrderModel> service) : CrudController<OrderModel>(service);

/// <summary>The cart of the current browser session. No account is needed until checkout.</summary>
public class ShoppingCartController(IShoppingCartService cart, CartSession session) : Controller
{
    public async Task<IActionResult> Index() => View(await cart.GetAsync(session.Id, session.UserId));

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

        return Done(p, "Added to your cart.");
    }

    public async Task<IActionResult> RemoveFromShoppingCart(int productId, int p = 0)
    {
        await cart.RemoveOneAsync(session.Id, productId);
        return Done(p, "Removed from your cart.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Choose(DeliveryMethod delivery, PaymentMethod payment, bool useCredit) =>
        ChangeAsync(() => cart.ChooseAsync(session.Id, delivery, payment, useCredit));

    /// <summary>Adds a coupon code or voucher.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> EnterCode(string code) => ChangeAsync(() => cart.EnterCodeAsync(session.Id, code));

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> RemoveCode(string code) => ChangeAsync(() => cart.RemoveCodeAsync(session.Id, code));

    /// <summary>Chooses, or no longer chooses, an offer that costs points.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Redeem(int offerId, bool redeem) =>
        ChangeAsync(() => cart.RedeemAsync(session.Id, offerId, redeem));

    private async Task<IActionResult> ChangeAsync(Func<Task> change)
    {
        try
        {
            await change();
        }
        catch (DomainException e)
        {
            TempData.Alert("danger", e.Message);
        }

        return RedirectToAction(nameof(Index));
    }

    /// <param name="p">1 when the visitor came from a product page and wants to keep shopping.</param>
    private RedirectToActionResult Done(int p, string message)
    {
        if (p != 1) return RedirectToAction(nameof(Index));
        TempData.AlertHtml("success", $"{message} <a class='alert-link' href='{Url.Action(nameof(Index))}'>View cart</a>");
        return RedirectToAction("Index", "Home");
    }
}

/// <summary>Placing an order requires an account.</summary>
[Authorize]
public class CheckoutController(ICheckoutService checkout, IShoppingCartService cart, CartSession session) : Controller
{
    public IActionResult Index() => View();

    [HttpGet]
    public Task<IActionResult> Create() => FormAsync(new OrderModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(OrderModel model)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var id = await checkout.PlaceOrderAsync(session.Id, model, session.UserId);
                TempData.Alert("success", $"Thank you! Your order number is {id}.");
                return RedirectToAction(nameof(Index));
            }
            catch (DomainException e)
            {
                ModelState.AddModelError("", e.Message);
            }
        }

        return await FormAsync(model);
    }

    private async Task<IActionResult> FormAsync(OrderModel model)
    {
        ViewBag.Cart = await cart.GetAsync(session.Id, session.UserId);
        return View(User.IsInRole(Roles.Owner) ? "ManageCreate" : "Create", model);
    }
}

/// <summary>What the signed-in customer has earned.</summary>
[Authorize]
public class BenefitsController(IAccountService accounts, CartSession session) : Controller
{
    public async Task<IActionResult> Index() => View(await accounts.GetAsync(session.UserId, User.Identity!.Name));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EnterBirthday(DateOnly? birthday)
    {
        try
        {
            if (birthday is null) throw new DomainException("Enter your birthday.");
            await accounts.EnterBirthdayAsync(session.UserId, User.Identity!.Name, birthday.Value);
            TempData.Alert("success", "Your birthday is saved.");
        }
        catch (DomainException e)
        {
            TempData.Alert("danger", e.Message);
        }

        return RedirectToAction(nameof(Index));
    }
}
