using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Common;

namespace ShopProject.Infrastructure.Persistence;

/// <summary>Saves the changes, and turns conflicts that PostgreSQL finds into messages for the user.</summary>
internal sealed class EfUnitOfWork(ApplicationDbContext context) : IUnitOfWork
{
    public async Task InTransactionAsync(Func<Task> work, CancellationToken ct = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        await work();
        await transaction.CommitAsync(ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException e)
        {
            throw new DomainException("Something in your order was changed at the same moment. Check it and try again.", e);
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
            throw new DomainException("You signed in twice at the same moment. Try again.", e);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation
        })
        {
            throw new DomainException("This item is still used by, or refers to, another item that prevents the change.", e);
        }
    }
}
