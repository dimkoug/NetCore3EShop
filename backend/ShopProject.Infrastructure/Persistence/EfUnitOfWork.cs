using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;

namespace ShopProject.Infrastructure.Persistence;

/// <summary>Saves the changes, and turns conflicts that PostgreSQL finds into messages for the user.</summary>
internal sealed class EfUnitOfWork(ApplicationDbContext context, ILogger<EfUnitOfWork> logger) : IUnitOfWork
{
    /// <summary>
    /// Every conflict means that another request did save, so this many simultaneous changes of one cart all succeed.
    /// </summary>
    private const int MaxAttempts = 10;

    public async Task<T> RepeatOnConflictAsync<T>(Func<Task<T>> work, CancellationToken ct = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await work();
            }
            catch (ConflictException e)
            {
                // What was loaded is outdated, and changes that were not saved must not be saved with the next attempt.
                context.ChangeTracker.Clear();
                if (attempt == MaxAttempts)
                {
                    logger.LogWarning(e, "A change was given up after {Attempts} attempts, each of which met another change", attempt);
                    throw;
                }
                // Of random length, so that requests that met once do not meet again.
                await Task.Delay(Random.Shared.Next(1, 10 * attempt), ct);
            }
        }
    }

    public async Task InTransactionAsync(Func<Task> work, CancellationToken ct = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        await work();
        await transaction.CommitAsync(ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        ChangeCartsWithTheirItems();
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException e)
        {
            throw Conflict(e);
        }
        // EF puts these two in an exception of its own.
        catch (Exception e) when (e.GetBaseException() is PostgresException
        {
            SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure
        })
        {
            throw Conflict(e);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Offers_Code"
        })
        {
            throw new DomainException("Another offer already has this coupon code.", e);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_LoyaltyLevels_Title" or "IX_LoyaltyLevels_MinSpend"
        })
        {
            throw new DomainException("There is already a level with this name or amount.", e);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
        {
            ConstraintName: "CK_ShopCategories_Circle" or "CK_BlogCategories_Circle"
        })
        {
            throw new DomainException("A category cannot be below itself. Choose another parent.", e);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { ConstraintName: "CK_ShopCategories_ParentHasProducts" })
        {
            throw new DomainException(
                "The chosen parent has products, so no category can be below it. Move its products to another category first.", e);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { ConstraintName: "CK_ProductShopCategories_Lowest" })
        {
            throw new DomainException("Products go only in the lowest categories. Choose one without categories below it.", e);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { ConstraintName: "CK_Products_Circle" })
        {
            throw new DomainException("A product cannot be below itself. Choose another parent.", e);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_ShoppingCarts_UserId"
        })
        {
            throw new ConflictException(e, "You signed in twice at the same moment. Try again.");
        }
        // Both requests added the same product, cart, customer, review or wish, or the cart was removed when its products had moved.
        catch (DbUpdateException e) when (e.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_ShoppingCarts_SessionId" or "IX_Customers_UserId" or "IX_Reviews_CustomerId_ProductId"
                or "IX_Wishes_CustomerId_ProductId" or "IX_Vouchers_OfferId_CustomerId"
                or "IX_OfferLines_OfferId_ProductId"
        } or PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation, TableName: "ShoppingCartItems"
        })
        {
            throw Conflict(e);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation
        })
        {
            throw new DomainException("This item is still used by, or refers to, another item that prevents the change.", e);
        }
    }

    /// <summary>Owners meet conflicts too, while they edit something that has nothing to do with an order.</summary>
    private ConflictException Conflict(Exception e) => new(e, context.ChangeTracker.Entries<ShoppingCart>().Any()
        ? "Something in your order was changed at the same moment. Check it and try again."
        : "This was changed at the same moment by somebody else. Check it and try again.");

    /// <summary>
    /// The version belongs to the row of the cart, and PostgreSQL only renews it when that row is written. So it is
    /// written whenever an item changes, even if nothing else in the cart does.
    /// </summary>
    private void ChangeCartsWithTheirItems()
    {
        if (context.ChangeTracker.Entries<CartItem>().All(i => i.State == EntityState.Unchanged)) return;
        foreach (var cart in context.ChangeTracker.Entries<ShoppingCart>().Where(c => c.State == EntityState.Unchanged))
            cart.Property(c => c.UpdatedAt).IsModified = true;
    }

    /// <summary>Another request changed the same data at the same moment. Trying again can help.</summary>
    private sealed class ConflictException(Exception cause, string message) : DomainException(message, cause);
}
