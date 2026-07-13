using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using LogWrapper.Configurations;
using LogWrapper.Enums;
using LogWrapper.Filters;
using LogWrapper.Interfaces;
using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Events;

namespace LogWrapper.Utilities;

public static class LoggerUtils
{
    /// <summary>
    ///     Configures Serilog with the given file.
    ///     <para><b>Warning:</b> Use LogWrapper.Host.LoggingBuilderExtensions.UseLogWrapper in .NET and .NET Core projects.</para>
    /// </summary>
    /// <param name="file">The file to read the configuration from.</param>
    /// <returns>The loaded LogWrapper configuration.</returns>
    public static LogConfiguration Configure(string file = "appsettings.json")
        => Configure(new ConfigurationBuilder().AddJsonFile(file).Build());

    /// <summary>
    ///     Configures Serilog with the given configuration.
    ///     <para><b>Warning:</b> Use LogWrapper.Host.LoggingBuilderExtensions.UseLogWrapper in .NET and .NET Core projects.</para>
    /// </summary>
    /// <param name="configuration">The configuration to read from.</param>
    /// <returns>The loaded LogWrapper configuration.</returns>
    public static LogConfiguration Configure(IConfiguration configuration)
    {
        // Read the current value
        var wrapperConfig = new LogConfiguration();
        configuration.GetSection("LogSettings").Bind(wrapperConfig);

        return Configure(wrapperConfig, configuration);
    }

    /// <summary>
    ///     Configures Serilog with the given configuration.
    ///     <para><b>Warning:</b> Use LogWrapper.Host.LoggingBuilderExtensions.UseLogWrapper in .NET and .NET Core projects.</para>
    /// </summary>
    /// <param name="wrapperConfig">The configuration to read from.</param>
    /// <returns>The loaded LogWrapper configuration.</returns>
    public static LogConfiguration Configure(LogConfiguration wrapperConfig)
        => Configure(wrapperConfig, null);

    private static LogConfiguration Configure(LogConfiguration wrapperConfig, IConfiguration? configuration)
    {
        var serilogConfig = new LoggerConfiguration();

        // Add default values (if not disabled) for common noisy namespaces, if not already set in the configuration
        var overrides = wrapperConfig.MinimumLevelOverrides ?? [];
        if (wrapperConfig.NoDefaultMinimumLevelOverrides != true)
        {
            overrides.TryAdd("Microsoft.AspNetCore", LogEventLevel.Warning);
            overrides.TryAdd("Microsoft.EntityFrameworkCore", LogEventLevel.Warning);
            overrides.TryAdd("System.Net.Http.HttpClient", LogEventLevel.Warning);
            overrides.TryAdd("Microsoft.Extensions.Http.DefaultHttpClientFactory", LogEventLevel.Warning);
        }

        // Setup minimum log levels
        foreach (var (ns, ll) in overrides)
            serilogConfig.MinimumLevel.Override(ns, ll);

        // Setup defaults
        wrapperConfig.LogLevel ??= Enum.Parse<LogLevels>(typeof(LogConfiguration).GetProperty(nameof(LogConfiguration.LogLevel))?.GetCustomAttribute<DefaultValueAttribute>()?.Value?.ToString() ?? nameof(LogLevels.Information));
        wrapperConfig.Sinks    ??= Enum.Parse<LogSinks>(typeof(LogConfiguration).GetProperty(nameof(LogConfiguration.Sinks))?.GetCustomAttribute<DefaultValueAttribute>()?.Value?.ToString() ?? nameof(LogSinks.Console));

        // Setup serilog based on appsettings.json
        if (configuration != null)
            serilogConfig.ReadFrom.Configuration(configuration);

        // Force load LogWrapper assemblies, (they are not used directly, so they would never be loaded otherwise)
        using var process        = Process.GetCurrentProcess();
        var       exceptions     = new List<(string file, Exception ex)>();
        var       interfaceType  = typeof(ISerilogConfigurator);
        var       sinkAssemblies = Directory.GetFiles(AppContext.BaseDirectory, "LogWrapper.Sink.*.dll").ToList();

        // If no file found add manually (probably single file publish mode?)
        if (sinkAssemblies.Count <= 0)
            sinkAssemblies.AddRange(Enum.GetValues<LogSinks>()
                                        .Where(sink => wrapperConfig.Sinks.Value.HasFlag(sink))
                                        .Select(sink => $"LogWrapper.Sink.{sink}"));

        // Load all the sink assemblies and configure them
        foreach (var sinkAssembly in sinkAssemblies)
            try
            {
                // Setup serilog based on the wrapper configuration
                var assembly = Path.IsPathFullyQualified(sinkAssembly)
                                   ? Assembly.LoadFrom(sinkAssembly)
                                   : Assembly.Load(new AssemblyName(sinkAssembly));

                foreach (var configuratorType in assembly.GetTypes()
                                                         .Where(type => interfaceType.IsAssignableFrom(type) && type is { IsInterface: false, IsAbstract: false }))
                {
                    var configurator = (ISerilogConfigurator?) Activator.CreateInstance(configuratorType);
                    if (configurator is not null && wrapperConfig.Sinks.Value.HasFlag(configurator.Sink))
                        configurator.Configure(wrapperConfig, serilogConfig);
                }
            }
            catch (Exception ex)
            {
                exceptions.Add((sinkAssembly, ex));
            }

        // If duplicated messages are not allowed, add the simple dedupe filter
        if (wrapperConfig.AllowDuplicatedMessages != true)
            serilogConfig.Filter.With(new SimpleDedupeFilter());

        // Configure global minimum log level
        serilogConfig.MinimumLevel.Is(wrapperConfig.LogLevel.Value.ToSerilogLevel());

        // Set the base logger
        Log.Logger = serilogConfig.CreateLogger();

        // Log any exceptions that occurred while loading the sinks
        exceptions.ForEach(t =>
        {
            Log.Logger.Error(t.ex, "Error loading LogWrapper sink from: {file}.", t.file);
            Debugger.Log(7, "LogWrapper", $"Error loading LogWrapper sink from: {t.file}: {t.ex.Message}");
            Console.Error.WriteLine($"[LogWrapper] Error loading LogWrapper sink from: {t.file}: {t.ex.Message}");
        });

        return wrapperConfig;
    }
}