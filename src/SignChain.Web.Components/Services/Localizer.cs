using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace SignChain.Web.Services;

/// <summary>
/// The language the app shows. The user's choice is kept in the browser's local storage; without a choice, the
/// browser's language is used when the app has it, and English otherwise. Components read their text through
/// this service and re-render when <see cref="Changed"/> is raised.
/// </summary>
public sealed class Localizer(IJSRuntime js)
{
    public AppLanguage Language { get; private set; } = AppLanguage.English;

    /// <summary>Raised after the language has changed.</summary>
    public event Action? Changed;

    /// <summary>The text for <paramref name="key"/> in the current language. An unknown key is returned as it is.</summary>
    public string this[string key] => UiText.Get(key)?.Get(Language) ?? key;

    /// <summary>The text for <paramref name="key"/> with its {0}, {1}, ... placeholders filled in.</summary>
    public string Format(string key, params object?[] args) =>
        string.Format(CultureInfo.InvariantCulture, this[key], args);

    /// <summary>
    /// Like <see cref="Format"/>, for a text that contains markup. Each argument is HTML-encoded, so a file name
    /// or any other value from the user cannot add markup of its own.
    /// </summary>
    public MarkupString Html(string key, params object?[] args)
    {
        var encoded = args
            .Select(arg => WebUtility.HtmlEncode(Convert.ToString(arg, CultureInfo.InvariantCulture) ?? string.Empty))
            .Cast<object?>()
            .ToArray();
        return new MarkupString(string.Format(CultureInfo.InvariantCulture, this[key], encoded));
    }

    /// <summary>Sets the language, keeps the choice for the next visit and updates the page's language attribute.</summary>
    public async Task SetLanguageAsync(AppLanguage language)
    {
        Language = language;
        await ApplyAsync(persist: true);
        Changed?.Invoke();
    }

    /// <summary>Reads the saved language, or else the browser's, before the first page renders.</summary>
    public async Task LoadAsync()
    {
        var language = AppLanguage.English;
        try
        {
            var stored = await js.InvokeAsync<string?>("signchainStoredLanguage");
            var browser = stored is null ? await js.InvokeAsync<string?>("signchainBrowserLanguage") : null;
            language = Languages.FromTag(stored) ?? Languages.FromTag(browser) ?? AppLanguage.English;
        }
        catch (JSException)
        {
            // Local storage is unavailable or the browser has no language tag: the app stays in English.
        }

        Language = language;
        await ApplyAsync(persist: false);
    }

    private async Task ApplyAsync(bool persist)
    {
        try
        {
            await js.InvokeVoidAsync("signchainApplyLanguage", Languages.Code(Language), persist);
        }
        catch (JSException)
        {
            // The page keeps its language attribute; the app itself still changes language.
        }
    }
}
