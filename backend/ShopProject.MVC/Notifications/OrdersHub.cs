using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;

namespace ShopProject.MVC.Notifications;

/// <summary>Owners connect here to hear of new orders. The messages name customers, so nobody else may.</summary>
[Authorize(Roles = Roles.Owner)]
public class OrdersHub : Hub;

/// <summary>Passes every new order on to all owners who have the management area open.</summary>
public class OrderBroadcaster(IOrderFeed feed, IHubContext<OrdersHub> hub, ILogger<OrderBroadcaster> logger)
    : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await foreach (var order in feed.ListenAsync(stoppingToken))
                    await hub.Clients.All.SendAsync("OrderPlaced", order, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                // Orders placed meanwhile are not announced later, but they are in the order list.
                logger.LogWarning(e, "Lost the connection for new orders, trying again in {Delay}", RetryDelay);
                await Task.Delay(RetryDelay, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }
}
