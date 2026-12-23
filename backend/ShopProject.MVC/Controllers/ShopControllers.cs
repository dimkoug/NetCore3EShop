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
using ShopProject.MVC.ViewModels;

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
public class OrdersController(ICrudService<OrderModel> service, IOwnerList<OrderModel> orders) : CrudController<OrderModel>(service)
{
    public override async Task<IActionResult> Index()
    {
        string q = Request.Query["q"];
        ViewBag.q = q;
        return View("Manage", await orders.SearchAsync(q, PageNumber, Pager.OwnerRows));
    }
}

/// <summary>The cart of the current browser session. No account is needed until checkout.</summary>
public class ShoppingCartController(IShoppingCartService cart, CartSession session) : Controller
{
    public async Task<IActionResult> Index() => View(await cart.GetAsync(session.Id, session.UserId));

    public async Task<IActionResult> AddToShoppingCart(int productId, int p = 0)
    {
        try
        {
            session.Use(await cart.AddAsync(session.Id, productId, userId: session.UserId));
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
        try
        {
            session.Use(await cart.RemoveAsync(session.Id, productId, userId: session.UserId));
        }
        catch (DomainException e)
        {
            TempData.Alert("danger", e.Message);
            return RedirectToAction(nameof(Index));
        }

        return Done(p, "Removed from your cart.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Choose(DeliveryMethod delivery, PaymentMethod payment, bool useCredit) =>
        ChangeAsync(() => cart.ChooseAsync(session.Id, delivery, payment, useCredit, session.UserId));

    /// <summary>Adds a coupon code or voucher.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> EnterCode(string code) => ChangeAsync(() => cart.EnterCodeAsync(session.Id, code, session.UserId));

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> RemoveCode(string code) => ChangeAsync(() => cart.RemoveCodeAsync(session.Id, code, session.UserId));

    /// <summary>Chooses, or no longer chooses, an offer that costs points.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Redeem(int offerId, bool redeem) =>
        ChangeAsync(() => cart.RedeemAsync(session.Id, offerId, redeem, session.UserId));

    private async Task<IActionResult> ChangeAsync(Func<Task<string>> change)
    {
        try
        {
            session.Use(await change());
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

/// <summary>
/// The checkout, one page per step: account or guest, address, delivery and payment, review. The address waits in the
/// browser until the order is placed; delivery and payment belong to the cart.
/// </summary>
public class CheckoutController(
    ICheckoutService checkout, IShoppingCartService cart, CartSession session, CheckoutAddress saved, RequestLimits limits) : Controller
{
    /// <summary>The page after the order.</summary>
    public IActionResult Index() => View();

    /// <summary>First step: with or without an account.</summary>
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        if (User.Identity!.IsAuthenticated) return RedirectToAction(nameof(Address));
        return await StepAsync(nameof(Create), null);
    }

    [HttpGet]
    public Task<IActionResult> Address() =>
        StepAsync(nameof(Address), saved.Find() ?? new OrderModel { Email = User.Identity!.Name ?? "" });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Address(OrderModel address)
    {
        if (!ModelState.IsValid) return await StepAsync(nameof(Address), address);
        if (!saved.TrySave(address))
        {
            ModelState.AddModelError("", "This address is too long. Please shorten it.");
            return await StepAsync(nameof(Address), address);
        }
        return RedirectToAction(nameof(Delivery));
    }

    [HttpGet]
    public async Task<IActionResult> Delivery() =>
        saved.Find() is { } address ? await StepAsync(nameof(Delivery), address) : RedirectToAction(nameof(Address));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delivery(DeliveryMethod delivery, PaymentMethod payment, bool useCredit)
    {
        try
        {
            session.Use(await cart.ChooseAsync(session.Id, delivery, payment, useCredit, session.UserId));
            return RedirectToAction(nameof(Review));
        }
        catch (DomainException e)
        {
            TempData.Alert("danger", e.Message);
            return RedirectToAction(nameof(Delivery));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Review() =>
        saved.Find() is { } address ? await StepAsync(nameof(Review), address) : RedirectToAction(nameof(Address));

    /// <param name="expectedTotal">The total the customer saw. An order at any other price is refused.</param>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(decimal expectedTotal)
    {
        if (saved.Find() is not { } order) return RedirectToAction(nameof(Address));
        try
        {
            if (session.UserId is null) limits.CheckGuestOrder(order.Email, HttpContext.Connection.RemoteIpAddress);
            order.ExpectedTotal = expectedTotal;
            var id = await checkout.PlaceOrderAsync(session.Id, order, session.UserId);
            saved.Forget();
            TempData.Alert("success", $"Thank you! Your order number is {id}.");
            return RedirectToAction(nameof(Index));
        }
        catch (DomainException e)
        {
            ModelState.AddModelError("", e.Message);
            return await StepAsync(nameof(Review), order);
        }
    }

    /// <summary>Shows a step, or the cart if there is nothing to order.</summary>
    private async Task<IActionResult> StepAsync(string step, OrderModel address)
    {
        var current = await cart.GetAsync(session.Id, session.UserId);
        if (current.Lines.Count == 0) return RedirectToAction("Index", "ShoppingCart");
        ViewBag.Cart = current;
        return View(step, address);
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
