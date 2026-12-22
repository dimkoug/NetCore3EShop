using ShopProject.Application.Models;

namespace ShopProject.MVC.ViewModels;

/// <summary>The categories directly below one parent, or the top level without one.</summary>
public sealed record CategoryBranch(ILookup<int?, ShopCategoryModel> ByParent, int? ParentId, string Title);
