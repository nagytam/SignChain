namespace SignChain.Web.Services;

/// <summary>The languages the app is written in, in the order the language selector lists them.</summary>
public enum AppLanguage
{
    English,
    German,
    Italian,
    French,
    Spanish,
    Hungarian,
}

/// <summary>
/// A text in every supported language. All six values are required, so a text cannot be added without
/// its translations: the code does not compile until each language has one.
/// </summary>
public sealed record Localized<T>(T English, T German, T Italian, T French, T Spanish, T Hungarian)
{
    /// <summary>The value in <paramref name="language"/>.</summary>
    public T Get(AppLanguage language) => language switch
    {
        AppLanguage.German => German,
        AppLanguage.Italian => Italian,
        AppLanguage.French => French,
        AppLanguage.Spanish => Spanish,
        AppLanguage.Hungarian => Hungarian,
        _ => English,
    };
}

/// <summary>Language codes, names as the selector shows them, and the mapping from a browser's language tag.</summary>
public static class Languages
{
    public static IReadOnlyList<AppLanguage> All { get; } = Enum.GetValues<AppLanguage>();

    /// <summary>The ISO 639-1 code of the language, which is also the value of the selector's options.</summary>
    public static string Code(AppLanguage language) => language switch
    {
        AppLanguage.German => "de",
        AppLanguage.Italian => "it",
        AppLanguage.French => "fr",
        AppLanguage.Spanish => "es",
        AppLanguage.Hungarian => "hu",
        _ => "en",
    };

    /// <summary>The name of the language written in that language.</summary>
    public static string NativeName(AppLanguage language) => language switch
    {
        AppLanguage.German => "Deutsch",
        AppLanguage.Italian => "Italiano",
        AppLanguage.French => "Français",
        AppLanguage.Spanish => "Español",
        AppLanguage.Hungarian => "Magyar",
        _ => "English",
    };

    /// <summary>
    /// The language of a tag such as "de", "de-AT" or "hu_HU", or null when the app has no such language.
    /// </summary>
    public static AppLanguage? FromTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        var trimmed = tag.Trim();
        var end = trimmed.IndexOfAny(['-', '_']);
        var primary = end < 0 ? trimmed : trimmed[..end];
        foreach (var language in All)
        {
            if (string.Equals(Code(language), primary, StringComparison.OrdinalIgnoreCase))
            {
                return language;
            }
        }
        return null;
    }
}
