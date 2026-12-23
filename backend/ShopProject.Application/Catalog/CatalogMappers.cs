using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Content;

namespace ShopProject.Application.Catalog;

/// <summary>Products have rules of their own, so this uses their methods instead of copying field by field.</summary>
public sealed class ProductMapper(IRepository<ShopCategory> categories, IRepository<Tag> tags, IRepository<Product> products)
    : IEntityMapper<Product, ProductModel>
{
    public ProductModel ToModel(Product e) => new()
    {
        Id = e.Id, Title = e.Title, Description = e.Description,
        ParentId = e.ParentId, ParentTitle = e.Parent?.Title,
        VariantOfId = e.VariantOfId, HasVariants = e.Variants.Any(v => v is { Published: true, Deleted: false }),
        BrandId = e.BrandId, BrandTitle = e.Brand?.Title, Hero = e.Hero, Price = e.Price, Order = e.Order,
        Stock = e.Stock, Published = e.Published, Deleted = e.Deleted, Featured = e.Featured,
        SelectedCategories = [.. e.Categories.Select(c => c.Id)],
        SelectedTags = [.. e.Tags.Select(t => t.Id)],
        Media = [.. e.Media.Select(m => new MediaModel { Id = m.Id, MediaPath = m.MediaPath })],
        Attributes = [.. e.Attributes.Select(a => new ProductAttributeModel
        {
            ProductId = e.Id, ProductTitle = e.Title, FeatureAttributeId = a.Id,
            FeatureTitle = a.Feature?.Title, Title = a.Title
        })],
        Children = [.. e.Children.Select(ToModel)]
    };

    public async Task<Product> CreateAsync(ProductModel m, CancellationToken ct)
    {
        var product = new Product(Details(m));
        await ApplyRelatedAsync(m, product, ct);
        return product;
    }

    public async Task ApplyAsync(ProductModel m, Product e, CancellationToken ct)
    {
        e.Update(Details(m));
        await ApplyRelatedAsync(m, e, ct);
    }

    private static ProductDetails Details(ProductModel m) =>
        new(m.Title, m.Description, m.BrandId, m.Price, m.ParentId, m.Order, m.Published, m.Deleted, m.Featured);

    /// <summary>Links to other items and pictures.</summary>
    private async Task ApplyRelatedAsync(ProductModel m, Product e, CancellationToken ct)
    {
        if (m.VariantOfId != e.VariantOfId)
            e.BecomeVariantOf(m.VariantOfId is { } main
                ? (await products.FindManyAsync([main], ct)).FirstOrDefault() ?? throw new DomainException("The main product no longer exists.")
                : null);
        e.SetHero(PictureField.Change(e.Hero, m.Hero));
        e.ReplaceCategories(await categories.FindManyAsync(m.SelectedCategories, ct));
        e.ReplaceTags(await tags.FindManyAsync(m.SelectedTags, ct));
        foreach (var path in m.NewMedia) e.AddMedia(new Media { MediaPath = path });
    }
}

public sealed class BrandMapper : ContentMapper<Brand, BrandModel>
{
    public override BrandModel ToModel(Brand e) =>
        new() { Id = e.Id, Title = e.Title, Published = e.Published, Deleted = e.Deleted };

    protected override void Apply(BrandModel m, Brand e)
    {
        e.Title = m.Title;
        e.Published = m.Published;
        e.Deleted = m.Deleted;
    }
}

public sealed class ShopCategoryMapper(FeatureMapper features) : ContentMapper<ShopCategory, ShopCategoryModel>
{
    public override ShopCategoryModel ToModel(ShopCategory e) => new()
    {
        Id = e.Id, Title = e.Title, ParentId = e.ParentId, ParentTitle = e.Parent?.Title, Hero = e.Hero,
        Order = e.Order, Published = e.Published, Deleted = e.Deleted,
        Features = [.. e.Features.Select(features.ToModel)]
    };

    protected override void Apply(ShopCategoryModel m, ShopCategory e)
    {
        e.Title = m.Title;
        e.ParentId = m.ParentId;
        e.Hero = PictureField.Change(e.Hero, m.Hero);
        e.Order = m.Order;
        e.Published = m.Published;
        e.Deleted = m.Deleted;
    }
}

public sealed class FeatureMapper(IRepository<ShopCategory> categories, FeatureAttributeMapper attributes)
    : ContentMapper<Feature, FeatureModel>
{
    public override FeatureModel ToModel(Feature e) => new()
    {
        Id = e.Id, Title = e.Title, Published = e.Published, Deleted = e.Deleted,
        SelectedCategories = [.. e.Categories.Select(c => c.Id)],
        Attributes = [.. e.Attributes.Select(attributes.ToModel)]
    };

    public override async Task ApplyAsync(FeatureModel m, Feature e, CancellationToken ct)
    {
        e.Title = m.Title;
        e.Published = m.Published;
        e.Deleted = m.Deleted;
        e.Categories.ReplaceWith(await categories.FindManyAsync(m.SelectedCategories, ct));
    }
}

public sealed class FeatureAttributeMapper : ContentMapper<FeatureAttribute, FeatureAttributeModel>
{
    public override FeatureAttributeModel ToModel(FeatureAttribute e) => new()
    {
        Id = e.Id, Title = e.Title, FeatureId = e.FeatureId, FeatureTitle = e.Feature?.Title,
        Published = e.Published, Deleted = e.Deleted
    };

    protected override void Apply(FeatureAttributeModel m, FeatureAttribute e)
    {
        e.Title = m.Title;
        e.FeatureId = m.FeatureId;
        e.Published = m.Published;
        e.Deleted = m.Deleted;
    }
}
