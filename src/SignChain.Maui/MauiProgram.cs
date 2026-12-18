using SignChain.Maui.Services;
using SignChain.Maui.ViewModels;

namespace SignChain.Maui;

public static class MauiProgram
{
    /// <summary>Windows entry: the MAUI host builds the app; this adds the services.</summary>
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        Configure(builder);
        return builder.Build();
    }

    /// <summary>Registers the app's services. Used by both the Windows host and the Linux host.</summary>
    public static void Configure(MauiAppBuilder builder)
    {
        builder.Services.AddSingleton<ChainService>();
        builder.Services.AddSingleton(sp => new MainViewModel(
            sp.GetRequiredService<ChainService>(),
            FileSystem.Current.AppDataDirectory));
        builder.Services.AddTransient(sp => new MainPage(sp.GetRequiredService<MainViewModel>()));
    }
}
