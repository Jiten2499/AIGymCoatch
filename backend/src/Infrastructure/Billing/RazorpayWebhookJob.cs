using LifeFitAI.Application.Platform;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Infrastructure.Billing;

public sealed class RazorpayWebhookJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<RazorpayWebhookJob> _logger;

    public RazorpayWebhookJob(IServiceScopeFactory scopes, ILogger<RazorpayWebhookJob> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken).ConfigureAwait(false);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ProcessRazorpayWebhooksCommand(), stoppingToken).ConfigureAwait(false);
                await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ReconcilePendingSignupsCommand(), stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "Razorpay webhook processing failed");
            }

            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken).ConfigureAwait(false);
        }
    }
}
