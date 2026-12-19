using LifeFitAI.Application.Platform;

namespace LifeFitAI.Api.Logging;

public sealed class LogLevelLoader : IHostedService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogLevelController _levels;
    private readonly ILogger<LogLevelLoader> _logger;

    public LogLevelLoader(IServiceScopeFactory scopes, ILogLevelController levels, ILogger<LogLevelLoader> logger)
    {
        _scopes = scopes;
        _levels = levels;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var setting = await scope.ServiceProvider.GetRequiredService<ILogSettingsStore>().GetAsync(cancellationToken).ConfigureAwait(false);
            if (setting is not null)
            {
                _levels.Apply(setting.Level);
            }
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "The saved log level could not be loaded");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
