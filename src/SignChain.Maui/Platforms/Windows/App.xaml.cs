using Microsoft.Maui;
using Microsoft.Maui.Hosting;

namespace SignChain.Maui.WinUI;

/// <summary>Windows host: builds the same MAUI app as every other target.</summary>
public partial class App : MauiWinUIApplication
{
    public App()
    {
        InitializeComponent();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
