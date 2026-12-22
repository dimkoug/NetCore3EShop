using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Ordering;
using ShopProject.MVC.Services;

namespace ShopProject.MVC.Components;

/// <summary>A short view of the current cart, for other pages.</summary>
public class ShoppingCartSummary(IShoppingCartService cart, CartSession session) : ViewComponent
{
    /// <param name="view">"Default" for the header link, "Lines" for the order summary at checkout.</param>
    public async Task<IViewComponentResult> InvokeAsync(string view = "Default") =>
        View(view, await cart.GetAsync(session.Id));
}
