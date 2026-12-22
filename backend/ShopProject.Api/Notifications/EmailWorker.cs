using ShopProject.Application.Abstractions;
using ShopProject.Infrastructure.Email;

namespace ShopProject.Api.Notifications;

/// <summary>Sends the emails of both shops in the background.</summary>
public sealed class EmailWorker(IServiceScopeFactory scopes, EmailSettings settings, ILogger<EmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!settings.Enabled)
        {
            logger.LogWarning("Email:Host is not set, so emails are discarded");
            return;
        }

        using var timer = new PeriodicTimer(settings.Interval);
        try
        {
            do
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<IEmailDelivery>().SendDueAsync(stoppingToken);
                }
                catch (Exception e) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(e, "Looking for emails to send failed; trying again");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
