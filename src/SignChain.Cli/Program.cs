namespace SignChain.Cli;

internal static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            return Commands.Run(Arguments.Parse(args), Console.Out);
        }
        catch (UsageException ex)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            Console.Error.WriteLine();
            Console.Error.WriteLine(Commands.Usage);
            return 2;
        }
        catch (SignChainException ex)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return 1;
        }
    }
}
