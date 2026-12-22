using LifeFitAI.Api.Extensions;
using LifeFitAI.Api.Logging;
using LifeFitAI.Application.Platform;
using Serilog;
using Serilog.Core;
using Serilog.Events;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.WebHost.ConfigureKestrel(options =>
    {
        var bytes = builder.Configuration.GetValue("Security:MaxRequestBytes", 1_048_576);
        var generalLimit = Math.Clamp(bytes, 1024, 10_485_760);
        options.Limits.MaxRequestBodySize = Math.Max(generalLimit, GrowFitBuildLimits.MaxUploadBytes + 1024);
        options.Limits.MaxRequestHeadersTotalSize = 32 * 1024;
        options.Limits.MaxRequestLineSize = 8 * 1024;
    });
    var configuredLevel = builder.Configuration["Serilog:MinimumLevel:Default"];
    var initialLevel = Enum.TryParse<LogEventLevel>(configuredLevel, ignoreCase: true, out var parsedLevel)
        ? parsedLevel
        : LogEventLevel.Information;
    var levelSwitch = new LoggingLevelSwitch(initialLevel);
    builder.Host.UseLifeFitSerilog(levelSwitch);
    builder.Services.AddSingleton(levelSwitch);
    builder.Services.AddSingleton<ILogLevelController, SerilogLogLevelController>();
    builder.Services.AddHostedService<LogLevelLoader>();
    builder.Services.AddLifeFitPlatform(builder.Configuration, builder.Environment);

    var app = builder.Build();
    app.UseLifeFitPlatform();
    app.Run();
}
catch (Exception exception)
{
    Log.Fatal(exception, "LifeFit AI API terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

public partial class Program;
