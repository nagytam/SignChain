using System.Resources;
using Syncfusion.Blazor;

namespace SignChain.Web.Services;

/// <summary>
/// The built-in texts of the Syncfusion components, such as the upload area's "Browse...", in the app's language.
/// A key the app does not translate keeps Syncfusion's own text.
/// </summary>
public sealed class SyncfusionTexts(Localizer localizer) : ISyncfusionStringLocalizer
{
    private readonly SyncfusionStringLocalizer _defaults = new();

    public ResourceManager ResourceManager => _defaults.ResourceManager;

    public string GetText(string key)
    {
        var entry = UiText.Get(key);
        return entry is null ? _defaults.GetText(key) : entry.Get(localizer.Language);
    }
}
