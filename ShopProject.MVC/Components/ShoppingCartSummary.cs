using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Ordering;
using ShopProject.MVC.Services;

namespace ShopProject.MVC.Components;

public class ShoppingCartSummary(IShoppingCartService cart, CartSession session) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() => View(await cart.GetAsync(session.Id));
}
