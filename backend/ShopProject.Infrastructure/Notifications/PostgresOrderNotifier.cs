using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShopProject.Application.Abstractions;
using ShopProject.Infrastructure.Persistence;

namespace ShopProject.Infrastructure.Notifications;

/// <summary>
/// Sends through PostgreSQL's NOTIFY, so that the API can reach the shop without a message server. Sending works
/// through PgBouncer; only listening does not.
/// </summary>
internal sealed class PostgresOrderNotifier(ApplicationDbContext context, ILogger<PostgresOrderNotifier> logger)
    : IOrderNotifier
{
    internal const string Channel = "order_placed";

    public async Task OrderPlacedAsync(OrderPlaced order)
    {
        try
        {
            var message = JsonSerializer.Serialize(order);
            await context.Database.ExecuteSqlAsync($"SELECT pg_notify({Channel}, {message})");
        }
        catch (Exception e)
        {
            logger.LogError(e, "Order {OrderId} was saved, but could not be announced", order.OrderId);
        }
    }
}
