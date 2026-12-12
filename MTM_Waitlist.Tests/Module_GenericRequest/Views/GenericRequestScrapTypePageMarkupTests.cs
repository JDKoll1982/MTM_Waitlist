using System.Xml.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_GenericRequest.Views;

/// <summary>
/// The scrap step draws each type as a card that names it, says what it is, shows its picture and marks the one that
/// is chosen (owner direction, 2026-12-11).
/// </summary>
/// <remarks>
/// Read as markup rather than by activating the page, because the suite runs headless. What matters here is that the
/// card is a button the requester presses, that the picture is drawn from the packaged illustration rather than the
/// shared picture store, and that the chosen state is said twice — an accent outline and a ticked circle — so a
/// grayscale screen still tells the answer.
/// </remarks>
[TestClass]
public sealed class GenericRequestScrapTypePageMarkupTests
{
    private const string PagePath = @"MTM_Waitlist.GenericRequest\Views\GenericRequestScrapTypePage.xaml";

    [TestMethod]
    public void UI_GenericRequestScrapTypePageMarkupTests_AChoiceIsACardThatIsPressed()
    {
        var markup = ReadMarkup();
        var document = XDocument.Parse(markup);

        var list = document.Descendants().Single(element => element.Name.LocalName == "GridView");

        Assert.AreEqual(
            "{x:Bind ViewModel.Options}",
            (string?)list.Attribute("ItemsSource"),
            "every type the plant offers is drawn, in the order the plant lists them");
        Assert.AreEqual(
            "{StaticResource GenericRequestCardClickItemStyle}",
            (string?)list.Attribute("ItemContainerStyle"),
            "the list wears the one shared glowing card every choice in the flow wears");
        StringAssert.Contains(
            markup,
            "Command=\"{x:Bind SelectCommand}\"",
            "the card is the choice, so pressing it states the type through the card's own command");
        StringAssert.Contains(markup, "{x:Bind ScrapType}", "and the card names the type");
        StringAssert.Contains(markup, "{x:Bind Description}", "with what that type is");
        StringAssert.Contains(
            markup,
            "Source=\"{x:Bind IllustrationPath, Converter={StaticResource ImagePathConverter}}\"",
            "and the illustration that belongs to it, from the package rather than the share");
    }

    [TestMethod]
    public void UI_GenericRequestScrapTypePageMarkupTests_TheChosenCardSaysSoTwice()
    {
        var markup = ReadMarkup();

        StringAssert.Contains(
            markup,
            "BorderBrush=\"{ThemeResource AccentFillColorDefaultBrush}\"",
            "the chosen card wears the accent outline");
        StringAssert.Contains(markup, "Glyph=\"&#xE73E;\"", "and the circle beside it carries the tick");
        Assert.AreEqual(
            3,
            CountOccurrences(
                markup,
                "Visibility=\"{x:Bind IsSelected, Mode=OneWay, Converter={StaticResource BoolToVisibilityConverter}}\""),
            "the outline, the filled circle and the tick all follow the one chosen state, and follow it as it changes");
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = text.IndexOf(value, StringComparison.Ordinal);

        while (index >= 0)
        {
            count++;
            index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal);
        }

        return count;
    }

    private static string ReadMarkup() =>
        File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), PagePath));
}
