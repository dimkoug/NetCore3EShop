using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Catalog;

namespace ShopProject.MVC.Components;

/// <summary>The category panel in the header of every shop page.</summary>
public class CategoryMenu(ICategoryMenuService menu) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() => View(await menu.GetAsync());
}
