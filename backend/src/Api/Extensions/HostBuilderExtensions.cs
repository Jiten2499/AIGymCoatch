using Serilog;
using Serilog.Core;
using Serilog.Formatting.Compact;

namespace LifeFitAI.Api.Extensions;

public static class HostBuilderExtensions
{
    public static IHostBuilder UseLifeFitSerilog(this IHostBuilder host, LoggingLevelSwitch levelSwitch)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(levelSwitch);
        Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

        return host.UseSerilog((context, _, configuration) =>
        {
            var logDirectory = Path.Combine(context.HostingEnvironment.ContentRootPath, "logs");
            Directory.CreateDirectory(logDirectory);

            configuration
                .ReadFrom.Configuration(context.Configuration)
                .MinimumLevel.ControlledBy(levelSwitch)
                .Enrich.FromLogContext()
                .WriteTo.Console(new RenderedCompactJsonFormatter())
                .WriteTo.File(
                    new CompactJsonFormatter(),
                    Path.Combine(logDirectory, "lifefit-.json"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 14,
                    shared: true);
        });
    }
}
