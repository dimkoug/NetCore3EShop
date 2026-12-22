using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Common;

namespace ShopProject.Infrastructure.Persistence;

/// <summary>Saves the changes, and turns "still in use" errors of PostgreSQL into a message for the user.</summary>
internal sealed class EfUnitOfWork(ApplicationDbContext context) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await context.SaveChangesAsync(ct);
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
