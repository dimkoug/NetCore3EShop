using ShopProject.Domain.Catalog;

namespace ShopProject.Application.Abstractions;

public interface IReviewRepository : IRepository<Review>
{
    /// <summary>The average of the approved reviews of a product, and how many there are.</summary>
    Task<(double Average, int Count)> RateAsync(int productId, CancellationToken ct = default);

    /// <summary>What the public sees, the last one first.</summary>
    Task<(List<Review> Items, int TotalCount)> ListApprovedAsync(int productId, int page, int pageSize, CancellationToken ct = default);

    /// <summary>All that a customer wrote, with the products.</summary>
    Task<List<Review>> ListByAsync(string userId, CancellationToken ct = default);

    /// <summary>Ready to be changed.</summary>
    Task<Review?> FindByAsync(string userId, int productId, CancellationToken ct = default);

    /// <summary>Whether an order with this product was delivered to the customer and not taken back.</summary>
    Task<bool> HasReceivedAsync(string userId, int productId, CancellationToken ct = default);
}
