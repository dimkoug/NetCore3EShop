using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;

namespace ShopProject.Application.Catalog;

public sealed record Rating(double Average, int Count);

/// <summary>What everybody can read. Nothing in it leads to the customer.</summary>
public sealed record PublicReview(int Id, string Name, int Stars, string? Text, DateTime WrittenAt);

public sealed record OwnReview(int Id, string Name, int Stars, string? Text, ReviewStatus Status);

/// <param name="CanReview">Whether the product was delivered to the customer.</param>
public sealed record MyReview(bool CanReview, OwnReview? Review);

public interface IProductReviews
{
    /// <summary>Null while nobody has reviewed the product.</summary>
    Task<Rating?> RateAsync(int productId, CancellationToken ct = default);
    Task<PagedResult<PublicReview>> ListAsync(int productId, int page, int pageSize, CancellationToken ct = default);
    Task<MyReview> FindMineAsync(string userId, int productId, CancellationToken ct = default);

    /// <summary>All that one customer wrote, for their personal data.</summary>
    Task<IReadOnlyList<Review>> ListMineAsync(string userId, CancellationToken ct = default);

    /// <summary>Writes the only review of this customer for the product, or changes it.</summary>
    /// <exception cref="DomainException">The customer has not received the product, or something is missing.</exception>
    Task WriteAsync(string userId, int productId, int stars, string? name, string? text, CancellationToken ct = default);

    /// <returns>False when there is none.</returns>
    Task<bool> RemoveAsync(string userId, int productId, CancellationToken ct = default);
}

public sealed class ProductReviews(
    IReviewRepository reviews, ICustomerRepository customers, IUnitOfWork unitOfWork, TimeProvider clock) : IProductReviews
{
    public async Task<Rating?> RateAsync(int productId, CancellationToken ct = default) =>
        await reviews.RateAsync(productId, ct) is { Count: > 0 } found ? new Rating(Math.Round(found.Average, 1), found.Count) : null;

    public async Task<PagedResult<PublicReview>> ListAsync(int productId, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        var (items, total) = await reviews.ListApprovedAsync(productId, page, pageSize, ct);
        return new([.. items.Select(r => new PublicReview(r.Id, r.Name, r.Stars, r.Text, r.WrittenAt))], total, page, pageSize);
    }

    public async Task<MyReview> FindMineAsync(string userId, int productId, CancellationToken ct = default) =>
        await reviews.FindByAsync(userId, productId, ct) is { } r
            ? new MyReview(true, new OwnReview(r.Id, r.Name, r.Stars, r.Text, r.Status))
            : new MyReview(await reviews.HasReceivedAsync(userId, productId, ct), null);

    public async Task<IReadOnlyList<Review>> ListMineAsync(string userId, CancellationToken ct = default) => await reviews.ListByAsync(userId, ct);

    /// <summary>Repeated when two requests write the first review at the same moment: the second then changes it.</summary>
    public Task WriteAsync(string userId, int productId, int stars, string? name, string? text, CancellationToken ct = default) =>
        unitOfWork.RepeatOnConflictAsync(async () =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            if (await reviews.FindByAsync(userId, productId, ct) is { } review)
            {
                review.Change(stars, name, text, now);
            }
            else
            {
                if (!await reviews.HasReceivedAsync(userId, productId, ct) || await customers.FindByUserAsync(userId, ct) is not { } customer)
                    throw new DomainException("You can review a product after it was delivered to you.");
                reviews.Add(new Review(productId, customer.Id, stars, name, text, now));
            }
            await unitOfWork.SaveChangesAsync(ct);
            return true;
        }, ct);

    public async Task<bool> RemoveAsync(string userId, int productId, CancellationToken ct = default)
    {
        if (await reviews.FindByAsync(userId, productId, ct) is not { } review) return false;
        reviews.Remove(review);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }
}

public sealed class ReviewMapper : IEntityMapper<Review, ReviewModel>
{
    public ReviewModel ToModel(Review e) => new()
    {
        Id = e.Id, ProductId = e.ProductId, ProductTitle = e.Product?.Title, Name = e.Name, Stars = e.Stars, Text = e.Text,
        WrittenAt = e.WrittenAt, Status = e.Status
    };

    public Task<Review> CreateAsync(ReviewModel m, CancellationToken ct) => throw new DomainException("Only customers write reviews.");

    public Task ApplyAsync(ReviewModel m, Review e, CancellationToken ct)
    {
        // Otherwise a text that the owner never saw could become public.
        if ((m.Stars, m.Name, m.Text) != (e.Stars, e.Name, e.Text))
            throw new DomainException("The customer has changed this review. Load the page again and look at it.");
        e.Decide(m.Status!.Value);
        return Task.CompletedTask;
    }
}
