using Serilog;
using Serilog.Events;

namespace SignChain.Cli;

internal static class Program
{
    /// <summary>Optional log level: Verbose, Debug, Information (default), Warning, Error or Fatal.</summary>
    private const string LevelVariable = "SIGNCHAIN_LOG_LEVEL";

    public static int Main(string[] args)
    {
        Log.Logger = CreateLogger();
        try
        {
            return Commands.Run(Arguments.Parse(args), Console.Out);
        }
        catch (UsageException ex)
        {
            Log.Warning("Invalid command line: {Message}", ex.Message);
            Console.Error.WriteLine($"error: {ex.Message}");
            Console.Error.WriteLine();
            Console.Error.WriteLine(Commands.Usage);
            return 2;
        }
        catch (SignChainException ex)
        {
            Log.Error("Command failed: {Message}", ex.Message);
            Console.Error.WriteLine($"error: {ex.Message}");
            return 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error(ex, "Command failed: {Message}", ex.Message);
            Console.Error.WriteLine($"error: {ex.Message}");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    private static ILogger CreateLogger()
    {
        var level = Enum.TryParse<LogEventLevel>(Environment.GetEnvironmentVariable(LevelVariable), ignoreCase: true, out var parsed)
            ? parsed
            : LogEventLevel.Information;

        // Everything goes to stderr so that command output on stdout stays clean for pipes and scripts.
        return new LoggerConfiguration()
            .MinimumLevel.Is(level)
            .WriteTo.Console(
                standardErrorFromLevel: LogEventLevel.Verbose,
                outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }
}
