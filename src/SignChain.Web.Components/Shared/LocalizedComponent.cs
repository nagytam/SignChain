using Microsoft.AspNetCore.Components;
using SignChain.Web.Services;

namespace SignChain.Web.Shared;

/// <summary>
/// A component whose text follows the app's language. It re-renders when the language changes, so a page shows the
/// new language at once, without a reload and without losing the chain open in the page.
/// </summary>
public abstract class LocalizedComponent : ComponentBase, IDisposable
{
    private Localizer? _localizer;

    /// <summary>The app's language and its texts.</summary>
    [Inject]
    protected Localizer L
    {
        get => _localizer ?? throw new InvalidOperationException("The localizer has not been injected.");
        set
        {
            if (_localizer is not null)
            {
                _localizer.Changed -= OnLanguageChanged;
            }

            _localizer = value;
            _localizer.Changed += OnLanguageChanged;
        }
    }

    /// <summary>Stops following the language when the component is removed from the page.</summary>
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases what the component listens to. A derived component that subscribes to more events overrides this.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing && _localizer is not null)
        {
            _localizer.Changed -= OnLanguageChanged;
        }
    }

    private void OnLanguageChanged() => _ = InvokeAsync(StateHasChanged);
}
