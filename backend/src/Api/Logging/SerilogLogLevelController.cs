using LifeFitAI.Application.Platform;
using Serilog.Core;
using Serilog.Events;

namespace LifeFitAI.Api.Logging;

public sealed class SerilogLogLevelController : ILogLevelController
{
    private readonly LoggingLevelSwitch _levelSwitch;

    public SerilogLogLevelController(LoggingLevelSwitch levelSwitch) => _levelSwitch = levelSwitch;

    public string Current => _levelSwitch.MinimumLevel switch
    {
        LogEventLevel.Verbose => "Verbose",
        LogEventLevel.Debug => "Debug",
        LogEventLevel.Warning => "Warning",
        LogEventLevel.Error => "Error",
        LogEventLevel.Fatal => "Fatal",
        _ => "Information",
    };

    public void Apply(string level)
    {
        _levelSwitch.MinimumLevel = level switch
        {
            "Verbose" => LogEventLevel.Verbose,
            "Debug" => LogEventLevel.Debug,
            "Warning" => LogEventLevel.Warning,
            "Error" => LogEventLevel.Error,
            "Fatal" => LogEventLevel.Fatal,
            _ => LogEventLevel.Information,
        };
    }
}
