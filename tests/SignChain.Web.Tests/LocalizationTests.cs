using System.Text.RegularExpressions;
using SignChain.Web.Services;

namespace SignChain.Web.Tests;

[TestClass]
public class LocalizationTests
{
    private static readonly AppLanguage[] AllLanguages = Enum.GetValues<AppLanguage>();

    // A placeholder such as {0} must appear in every translation, or a text would show a raw "{0}" or lose a value.
    private static readonly Regex Placeholder = new(@"\{(\d+)\}", RegexOptions.CultureInvariant);

    [TestMethod]
    public void EveryUiTextHasANonEmptyTranslationInEveryLanguage()
    {
        foreach (var key in UiText.Keys)
        {
            var entry = UiText.Get(key)!;
            foreach (var language in AllLanguages)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.Get(language)), $"{key} has no text in {language}.");
            }
        }
    }

    [TestMethod]
    public void EveryUiTextUsesTheSamePlaceholdersInEveryLanguage()
    {
        foreach (var key in UiText.Keys)
        {
            var entry = UiText.Get(key)!;
            var expected = Indices(entry.English);
            foreach (var language in AllLanguages)
            {
                CollectionAssert.AreEquivalent(expected, Indices(entry.Get(language)).ToList(),
                    $"{key} has different placeholders in {language}.");
            }
        }
    }

    [TestMethod]
    public void EveryHelpTopicIsCompleteInEveryLanguage()
    {
        foreach (var id in HelpTopics.AllIds())
        {
            var english = HelpTopics.Get(id, AppLanguage.English);
            foreach (var language in AllLanguages)
            {
                var document = HelpTopics.Get(id, language);
                Assert.IsFalse(string.IsNullOrWhiteSpace(document.Title), $"{id} has no title in {language}.");
                Assert.IsTrue(document.Paragraphs.Length > 0, $"{id} has no paragraph in {language}.");
                Assert.IsTrue(document.Paragraphs.All(p => !string.IsNullOrWhiteSpace(p)), $"{id} has an empty paragraph in {language}.");
                Assert.IsTrue(document.Points.All(p => !string.IsNullOrWhiteSpace(p)), $"{id} has an empty point in {language}.");
                Assert.AreEqual(english.Paragraphs.Length, document.Paragraphs.Length, $"{id}: paragraph count differs in {language}.");
                Assert.AreEqual(english.Points.Length, document.Points.Length, $"{id}: point count differs in {language}.");
            }
        }
    }

    [TestMethod]
    [DataRow("en", AppLanguage.English)]
    [DataRow("de", AppLanguage.German)]
    [DataRow("de-AT", AppLanguage.German)]
    [DataRow("it_IT", AppLanguage.Italian)]
    [DataRow("FR", AppLanguage.French)]
    [DataRow("es-MX", AppLanguage.Spanish)]
    [DataRow("hu", AppLanguage.Hungarian)]
    public void BrowserLanguageTagsMapToTheirLanguage(string tag, AppLanguage expected)
    {
        Assert.AreEqual(expected, Languages.FromTag(tag));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("pt-BR")]
    public void UnsupportedOrMissingTagsHaveNoLanguage(string? tag)
    {
        Assert.IsNull(Languages.FromTag(tag));
    }

    [TestMethod]
    [DataRow("", HelpTopics.Start)]
    [DataRow("new", HelpTopics.New)]
    [DataRow("/new/", HelpTopics.New)]
    [DataRow("new?from=start", HelpTopics.New)]
    [DataRow("editor#blocks", HelpTopics.Editor)]
    [DataRow("blockchain", HelpTopics.Blockchain)]
    [DataRow("unknown", HelpTopics.Start)]
    public void EachPageHasItsOwnHelpTopic(string relativePath, string expected)
    {
        Assert.AreEqual(expected, HelpTopics.ForPath(relativePath));
    }

    [TestMethod]
    public void RelatedTopicsStayOnTheSamePage()
    {
        var related = HelpTopics.RelatedTo("new.members");
        CollectionAssert.Contains(related.ToList(), "new");
        CollectionAssert.Contains(related.ToList(), "new.members");
        Assert.IsTrue(related.All(id => id == "new" || id.StartsWith("new.", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void HtmlArgumentsAreEncoded()
    {
        var localizer = new Localizer(null!);

        var html = localizer.Html("create.step2", "<script>alert(1)</script>.signchain").Value;

        Assert.IsFalse(html.Contains("<script>", StringComparison.Ordinal));
        Assert.IsTrue(html.Contains("&lt;script&gt;", StringComparison.Ordinal));
    }

    [TestMethod]
    public void BlockchainArticleHasTheSameShapeInEveryLanguage()
    {
        var english = BlockchainArticle.Get(AppLanguage.English);
        foreach (var language in AllLanguages)
        {
            var article = BlockchainArticle.Get(language);
            Assert.IsFalse(string.IsNullOrWhiteSpace(article.Title), $"The article has no title in {language}.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(article.Lead), $"The article has no lead in {language}.");
            Assert.AreEqual(english.Sections.Length, article.Sections.Length, $"Section count differs in {language}.");
            for (var i = 0; i < english.Sections.Length; i++)
            {
                var expected = english.Sections[i];
                var section = article.Sections[i];
                Assert.IsFalse(string.IsNullOrWhiteSpace(section.Heading), $"Section {i + 1} has no heading in {language}.");
                Assert.AreEqual(expected.Paragraphs.Length, section.Paragraphs.Length, $"Section {i + 1}: paragraph count differs in {language}.");
                Assert.AreEqual(expected.Points.Length, section.Points.Length, $"Section {i + 1}: point count differs in {language}.");
                Assert.IsTrue(section.Paragraphs.Concat(section.Points).All(text => !string.IsNullOrWhiteSpace(text)),
                    $"Section {i + 1} has an empty text in {language}.");
            }
        }
    }

    [TestMethod]
    public void UnknownKeysAreShownAsTheyAre()
    {
        var localizer = new Localizer(null!);

        Assert.AreEqual("no.such.key", localizer["no.such.key"]);
    }

    private static List<string> Indices(string text) =>
        Placeholder.Matches(text).Select(m => m.Groups[1].Value).Distinct().Order().ToList();
}
