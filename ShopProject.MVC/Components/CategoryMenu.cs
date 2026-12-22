using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Catalog;

namespace ShopProject.MVC.Components;

public class CategoryMenu(ICategoryMenuService menu) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() => View(await menu.GetAsync());
}
