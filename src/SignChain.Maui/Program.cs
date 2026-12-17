#if LINUX
using Microsoft.Maui.Platform.Linux.Hosting;

namespace SignChain.Maui;

/// <summary>Linux entry point. Windows gets its entry point from the MAUI SDK.</summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args) => LinuxProgramHost.Run<App>(args, MauiProgram.Configure);
}
#endif
