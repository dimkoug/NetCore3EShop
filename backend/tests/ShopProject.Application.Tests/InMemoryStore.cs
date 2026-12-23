using ShopProject.Application.Abstractions;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Tests;

/// <summary>Assigns ids on add, like the database does; everything else is a plain list.</summary>
internal class InMemoryRepository<T> : IRepository<T> where T : Entity
{
    public List<T> Items { get; } = [];

    public InMemoryRepository<T> With(params T[] entities)
    {
        foreach (var entity in entities) Add(entity);
        return this;
    }

    public Task<List<T>> ListAsync(CancellationToken ct = default) => Task.FromResult(Items.ToList());

    public Task<List<T>> ListPlainAsync(CancellationToken ct = default) => ListAsync(ct);

    public Task<List<T>> FindManyAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default) =>
        Task.FromResult(Items.Where(i => ids.Contains(i.Id)).ToList());

    public Task<T?> FindAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Items.Find(i => i.Id == id));

    public Task<(List<T> Items, int TotalCount)> PageAsync(int page, int pageSize, CancellationToken ct = default) =>
        Task.FromResult((Items.Skip((page - 1) * pageSize).Take(pageSize).ToList(), Items.Count));

    public void Add(T entity)
    {
        Items.Add(entity);
        typeof(Entity).GetProperty(nameof(Entity.Id))!.SetValue(entity, Items.Count);
    }

    public void Remove(T entity) => Items.Remove(entity);
}

/// <summary>For prices no category is above another.</summary>
internal sealed class InMemoryCategories(params CategoryPlace[] places) : ICategoryTree
{
    public Task<List<CategoryPlace>> ListPlacesAsync(CancellationToken ct = default) => Task.FromResult(places.ToList());

    public Task<ILookup<int, int>> ListAncestorsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken ct = default) =>
        Task.FromResult(categoryIds.ToLookup(id => id));
}

internal sealed class InMemoryCarts : InMemoryRepository<ShoppingCart>, IShoppingCartRepository
{
    public Task<ShoppingCart?> FindBySessionAsync(string sessionId, CancellationToken ct = default) =>
        Task.FromResult(Items.Find(c => c.SessionId == sessionId));

    public Task<ShoppingCart?> FindByUserAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult(Items.Find(c => c.UserId == userId));
}

internal sealed class InMemorySearch(InMemoryRepository<Product> products) : IProductSearch
{
    public Task<(List<Product> Items, int TotalCount)> SearchAsync(ProductFilter filter, int page, int pageSize, CancellationToken ct = default) =>
        products.PageAsync(page, pageSize, ct);

    public Task<(List<Product> Items, int TotalCount)> ListAllAsync(string? title, int page, int pageSize, CancellationToken ct = default) =>
        products.PageAsync(page, pageSize, ct);

    public Task<List<ProductScope>> ListScopesAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default) =>
        Task.FromResult(products.Items.Where(p => ids.Contains(p.Id)).Select(p => new ProductScope(
            p.Id, p.Title, p.Price, p.BrandId, [.. p.Categories.Select(c => c.Id)], [.. p.Tags.Select(t => t.Id)])).ToList());

    public Task<List<Product>> ListVisibleAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default) =>
        Task.FromResult(products.Items.Where(p => ids.Contains(p.Id) && p.Published && !p.Deleted).ToList());

    public Task<List<Product>> ListFamilyAsync(int mainId, CancellationToken ct = default) =>
        Task.FromResult(products.Items.Where(p => p.Id == mainId || p.VariantOfId == mainId).ToList());

    public Task<List<int>> ListBoughtTogetherAsync(int productId, int count, CancellationToken ct = default) => Task.FromResult<List<int>>([]);

    public Task<List<Feature>?> ListFeaturesAsync(int categoryId, CancellationToken ct = default) => Task.FromResult<List<Feature>?>([]);

    public Task<List<Brand>> ListBrandsAsync(int? categoryId, CancellationToken ct = default) => Task.FromResult<List<Brand>>([]);
}

internal sealed class InMemoryOffers : InMemoryRepository<Offer>, IOfferRepository
{
    public List<Voucher> Vouchers { get; } = [];

    public Task<List<Offer>> ListActiveAsync(DateTime now, CancellationToken ct = default) =>
        Task.FromResult(Items.Where(o => o.IsActive(now)).ToList());

    public Task<List<Voucher>> FindVouchersAsync(IReadOnlyCollection<string> codes, CancellationToken ct = default) =>
        Task.FromResult(Vouchers.Where(v => codes.Contains(v.Code) && v.UsedAt is null).ToList());

    public Task<List<Voucher>> FindAllVouchersAsync(IReadOnlyCollection<string> codes, CancellationToken ct = default) =>
        Task.FromResult(Vouchers.Where(v => codes.Contains(v.Code)).ToList());

    public Task<List<Voucher>> ListVouchersAsync(int offerId, CancellationToken ct = default) =>
        Task.FromResult(Vouchers.Where(v => v.OfferId == offerId).ToList());

    public void Add(Voucher voucher) => Vouchers.Add(voucher);
}

internal sealed class InMemoryCustomers : InMemoryRepository<Customer>, ICustomerRepository
{
    public Task<List<NewsReader>> ListNewsReadersAsync(int offerId, string? group, int count, DateTime now, CancellationToken ct = default) =>
        Task.FromResult(new List<NewsReader>());

    public Task<string?> FindLevelAsync(int customerId, DateTime now, CancellationToken ct = default) => Task.FromResult<string?>(null);

    public Task<Customer?> FindByNewsKeyAsync(string key, CancellationToken ct = default) => Task.FromResult<Customer?>(null);

    public Task<bool> IsEmailConfirmedAsync(string userId, CancellationToken ct = default) => Task.FromResult(true);

    public List<SavedAddress> Addresses { get; } = [];
    public Task<List<SavedAddress>> ListAddressesAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult(Addresses.Where(a => Items.Exists(c => c.Id == a.CustomerId && c.UserId == userId)).Reverse().ToList());
    public void Add(SavedAddress address) => Addresses.Add(address);
    public void Remove(SavedAddress address) => Addresses.Remove(address);

    public List<Wish> Wishes { get; } = [];
    public Task<List<Wish>> ListWishesAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult(Wishes.Where(w => w.Customer.UserId == userId).Reverse().ToList());
    public void Add(Wish wish) => Wishes.Add(wish);
    public void Remove(Wish wish) => Wishes.Remove(wish);

    public Task<Customer?> FindByUserAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult(Items.Find(c => c.UserId == userId));

    public Task<Customer?> FindByReferralCodeAsync(string code, CancellationToken ct = default) =>
        Task.FromResult(Items.Find(c => c.ReferralCode == code));

    public Task<List<OfferUse>> ListOfferUsesAsync(int customerId, CancellationToken ct = default) =>
        Task.FromResult(new List<OfferUse>());
}

internal sealed class CountingUnitOfWork : IUnitOfWork
{
    public int Saves { get; private set; }

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        Saves++;
        return Task.CompletedTask;
    }

    /// <summary>Nobody else changes these lists, so once is enough.</summary>
    public Task<T> RepeatOnConflictAsync<T>(Func<Task<T>> work, CancellationToken ct = default) => work();

    /// <summary>Counts as one save: to everyone else it is.</summary>
    public async Task InTransactionAsync(Func<Task> work, CancellationToken ct = default)
    {
        var before = Saves;
        await work();
        Saves = before + 1;
    }
}

internal sealed class RecordingOutbox : IEmailOutbox
{
    public bool IsOn => true;
    public string Link(string path) => "https://shop.example" + path;
    public List<EmailMessage> Messages { get; } = [];

    public void Add(EmailMessage message) => Messages.Add(message);
}

internal sealed class RecordingNotifier(CountingUnitOfWork unitOfWork) : IOrderNotifier
{
    public List<(OrderPlaced Order, int SavesBefore)> Sent { get; } = [];

    public Task OrderPlacedAsync(OrderPlaced order)
    {
        Sent.Add((order, unitOfWork.Saves));
        return Task.CompletedTask;
    }
}

internal sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}
