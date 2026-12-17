namespace SignChain.Maui;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var mainPage = IPlatformApplication.Current!.Services.GetRequiredService<MainPage>();
        return new Window(mainPage) { Title = "SignChain", Width = 980, Height = 760 };
    }
}
