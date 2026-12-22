using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Ordering;
using ShopProject.MVC.Services;

namespace ShopProject.MVC.Components;

/// <summary>The link to the cart in the header of every page. It only counts, so that no page pays for working out prices.</summary>
public class ShoppingCartSummary(IShoppingCartService cart, CartSession session) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() => View(await cart.CountAsync(session.Id));
}
