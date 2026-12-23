using ShopProject.Infrastructure.Persistence;

namespace ShopProject.Api;

/// <summary>Deletes the old carts of visitors when the API starts, and then once a day.</summary>
public sealed class OldCartWorker(IServiceScopeFactory scopes, ILogger<OldCartWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1));
        try
        {
            do
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var deleted = await scope.ServiceProvider.GetRequiredService<OldCarts>().DeleteAsync(stoppingToken);
                    if (deleted > 0) logger.LogInformation("Deleted {Count} old carts of visitors", deleted);
                }
                catch (Exception e) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(e, "Deleting old carts failed; trying again tomorrow");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
