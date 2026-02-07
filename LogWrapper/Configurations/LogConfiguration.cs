using System.ComponentModel;
using LogWrapper.Enums;
using Serilog.Events;

namespace LogWrapper.Configurations;

/// <summary>
///     Log settings
/// </summary>
public class LogConfiguration
{
    /// <summary>
    ///     Minimum log level (default: <see cref="LogLevels.Information" />).
    /// </summary>
    [DefaultValue(LogLevels.Information)]
    public LogLevels? LogLevel { get; set; } = LogLevels.Information;

    /// <summary>
    ///     Log sinks. (default: <see cref="LogSinks.Console" />).
    /// </summary>
    [DefaultValue(LogSinks.Console)]
    public LogSinks? Sinks { get; set; } = LogSinks.Console;

    /// <summary>
    ///     Directory that will hold the log files. Only used if <see cref="Sinks" /> has <see cref="LogSinks.File" />.
    /// </summary>
    public string? LogFilesPath { get; init; }

    /// <summary>
    ///     Whether to allow duplicated message output or not.
    /// </summary>
    public bool? AllowDuplicatedMessages { get; set; } = false;

    /// <summary>
    ///     Set this to true to prevent the application of default minimum log level overrides.
    ///     By default, the following minimum log level overrides are applied.
    ///     <list type="bullet">
    ///         <item><b>Microsoft.AspNetCore</b>: Warning</item>
    ///         <item><b>Microsoft.EntityFrameworkCore</b>: Warning</item>
    ///         <item><b>System.Net.Http.HttpClient</b>: Warning</item>
    ///         <item><b>Microsoft.Extensions.Http.DefaultHttpClientFactory</b>: Warning</item>
    ///     </list>
    /// </summary>
    public bool? NoDefaultMinimumLevelOverrides { get; set; } = false;

    /// <summary>
    ///     Set the minimum log level for specific namespaces. This will override the global minimum log level for the specified namespaces.
    /// </summary>
    public Dictionary<string, LogEventLevel>? MinimumLevelOverrides { get; set; }
}