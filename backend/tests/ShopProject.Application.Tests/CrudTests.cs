using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Application.Content;
using ShopProject.Application.Models;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Content;

namespace ShopProject.Application.Tests;

public class CrudTests
{
    private readonly CountingUnitOfWork _unitOfWork = new();
    private readonly InMemoryRepository<Tag> _tags = new();
    private readonly InMemoryRepository<ShopCategory> _categories = new();
    private readonly InMemoryRepository<Product> _products = new();

    private CrudService<Tag, TagModel> TagService() => new(_tags, _unitOfWork, new TagMapper());

    private CrudService<Product, ProductModel> ProductService() =>
        new(_products, _unitOfWork, new ProductMapper(_categories, _tags, _products));

    [Fact]
    public async Task Add_returns_the_new_id_and_stores_the_values()
    {
        var id = await TagService().AddAsync(new TagModel { Title = "New", Published = true });

        var stored = await TagService().GetAsync(id);
        Assert.NotNull(stored);
        Assert.Equal("New", stored.Title);
        Assert.True(stored.Published);
    }

    [Fact]
    public async Task Updating_something_that_does_not_exist_reports_false() =>
        Assert.False(await TagService().UpdateAsync(new TagModel { Id = 42, Title = "x" }));

    [Fact]
    public async Task Removing_something_that_does_not_exist_reports_false() =>
        Assert.False(await TagService().RemoveAsync(42));

    [Fact]
    public async Task Page_reports_the_total_and_neighbours()
    {
        _tags.With([.. Enumerable.Range(1, 5).Select(i => new Tag { Title = $"T{i}" })]);

        var page = await TagService().GetPageAsync(2, 2);

        Assert.Equal(["T3", "T4"], page.Items.Select(t => t.Title));
        Assert.Equal((5, 3, true, true), (page.TotalCount, page.TotalPages, page.HasPrevious, page.HasNext));
    }

    [Fact]
    public async Task Page_numbers_below_one_mean_the_first_page()
    {
        _tags.With(new Tag { Title = "T" });

        Assert.Single((await TagService().GetPageAsync(-3, 0)).Items);
    }

    [Fact]
    public async Task Product_gets_the_selected_categories_and_tags()
    {
        _categories.With(new ShopCategory { Title = "Phones" }, new ShopCategory { Title = "Laptops" });
        _tags.With(new Tag { Title = "New" });

        var id = await ProductService().AddAsync(new ProductModel
        {
            Title = "Phone", BrandId = 1, Price = 5, SelectedCategories = [2], SelectedTags = [1]
        });

        var stored = await ProductService().GetAsync(id);
        Assert.Equal([2], stored!.SelectedCategories);
        Assert.Equal([1], stored.SelectedTags);
    }

    [Fact]
    public async Task Product_without_a_category_is_rejected() =>
        await Assert.ThrowsAsync<DomainException>(() =>
            ProductService().AddAsync(new ProductModel { Title = "Phone", BrandId = 1 }));

    [Fact]
    public async Task Editing_a_product_without_a_new_picture_keeps_the_old_one()
    {
        _categories.With(new ShopCategory { Title = "Phones" });
        var model = new ProductModel { Title = "Phone", BrandId = 1, Hero = "a.png", SelectedCategories = [1] };
        var id = await ProductService().AddAsync(model);

        await ProductService().UpdateAsync(new ProductModel
        {
            Id = id, Title = "Renamed", BrandId = 1, Hero = null, SelectedCategories = [1]
        });

        Assert.Equal("a.png", _products.Items.Single().Hero);
        Assert.Equal("Renamed", _products.Items.Single().Title);
    }

    [Fact]
    public async Task Category_menu_nests_children_under_their_parents()
    {
        var categories = new InMemoryCategories(new(3, "Smartphones", 2), new(2, "Phones", 1), new(1, "Electronics", null));

        var menu = await new CategoryMenuService(categories).GetAsync();

        var root = Assert.Single(menu);
        Assert.Equal("Smartphones", Assert.Single(Assert.Single(root.Children).Children).Title);
        Assert.Equal(["Electronics", "Phones", "Smartphones"], root.WithAllBelow().Select(c => c.Title));
    }

    /// <summary>What is below a hidden category could not be reached through it, so it is hidden too.</summary>
    [Fact]
    public async Task Category_menu_leaves_out_hidden_categories_but_owners_see_all()
    {
        var categories = new InMemoryCategories(
            new(1, "Electronics", null), new(2, "Draft", 1) { Visible = false }, new(3, "Below draft", 2), new(4, "Phones", 1));

        Assert.Equal(["Electronics", "Phones"], Titles(await new CategoryMenuService(categories).GetAsync()));
        Assert.Equal(["Electronics", "Draft", "Below draft", "Phones"], Titles(await new CategoryMenuService(categories).GetAllAsync()));

        static IEnumerable<string> Titles(IEnumerable<CategoryMenuItem> menu) => menu.SelectMany(c => c.WithAllBelow()).Select(c => c.Title);
    }
}
