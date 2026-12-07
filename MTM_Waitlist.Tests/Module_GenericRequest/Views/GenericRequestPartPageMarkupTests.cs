using System.Xml.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_GenericRequest.Views;

/// <summary>
/// The part step draws the two systems' answers as two columns of cards and asks nothing else about where the part
/// stands: a floor card already names its operation, and the sequence cards that used to follow the box are gone
/// (owner direction, 2026-12-07).
/// </summary>
/// <remarks>
/// Read as markup rather than by activating the page, because the suite runs headless. What the page must not draw is
/// as much the contract as what it must: the sequence list, its retry and its "no sequence" line were removed. The
/// remaining rules are that the box draws no suggestion list of its own, and that both columns are still there.
/// </remarks>
[TestClass]
public sealed class GenericRequestPartPageMarkupTests
{
    private const string PagePath = @"MTM_Waitlist.GenericRequest\Views\GenericRequestPartPage.xaml";

    private const string ResourcePath = @"MTM_Waitlist.GenericRequest\Strings\en-us\Resources.resw";

    private static readonly XNamespace s_xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <summary>
    /// A sequence is never asked for, so the page carries no sequence list, no sequence retry and no "no sequence can
    /// be attributed" line: the floor card's operation is the sequence, and a part card states the part alone.
    /// </summary>
    [TestMethod]
    public void UI_GenericRequestPartPageMarkupTests_TheSequenceCards_AreGoneFromThePage()
    {
        var markup = ReadMarkup();

        Assert.IsFalse(
            markup.Contains("ViewModel.Sequences", StringComparison.Ordinal),
            "no sequence list is bound: the sequence cards were removed because the floor cards state the operation");
        Assert.IsFalse(
            markup.Contains("OnSequenceClicked", StringComparison.Ordinal),
            "and no click handler for a sequence card is left behind");
        Assert.IsFalse(
            markup.Contains("RetrySequencesCommand", StringComparison.Ordinal),
            "nor a retry for a read the step no longer makes");
        Assert.IsFalse(
            markup.Contains("SequenceSectionVisibility", StringComparison.Ordinal),
            "and no section that has nothing left to draw");
        Assert.IsFalse(
            markup.Contains("<AutoSuggestBox", StringComparison.Ordinal),
            "the box draws no list of its own: the cards beneath it are the suggestions");
        Assert.IsTrue(markup.Contains("<TextBox", StringComparison.Ordinal), "the part number box must still be on the page");
    }

    /// <summary>
    /// Every question drawn as a checkbox says what it is asking. The label comes from the resource file, so an entry
    /// that has slipped inside another one leaves the box bare with nothing on screen to show the mistake.
    /// </summary>
    [TestMethod]
    public void UI_GenericRequestPartPageMarkupTests_EachCheckbox_CarriesALabelFromResources()
    {
        var labels = XDocument
            .Load(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ResourcePath))
            .Root!
            .Elements("data")
            .ToDictionary(
                element => (string)element.Attribute("name")!,
                element => (string?)element.Element("value"),
                StringComparer.Ordinal);

        var checkboxKeys = XDocument
            .Parse(ReadMarkup())
            .Descendants()
            .Where(element => element.Name.LocalName == "CheckBox")
            .Select(element => (string?)element.Attribute(s_xaml + "Uid"))
            .Where(key => !string.IsNullOrEmpty(key))
            .ToArray();

        Assert.IsTrue(checkboxKeys.Length >= 2, "both part questions on this step are checkboxes");

        foreach (var key in checkboxKeys)
        {
            var label = key + ".Content";

            Assert.IsTrue(
                labels.TryGetValue(label, out var value) && !string.IsNullOrWhiteSpace(value),
                $"the checkbox '{key}' has no label a person can read; '{label}' must be a top-level entry in Resources.resw");
        }
    }

    /// <summary>
    /// A coil and a flatstock state the part alone, so the page draws one detail card for them and nothing that asks
    /// where the part stands.
    /// </summary>
    [TestMethod]
    public void UI_GenericRequestPartPageMarkupTests_ACoilOrFlatstock_DrawsTheDetailCard()
    {
        var markup = ReadMarkup();

        StringAssert.Contains(
            markup,
            "{x:Bind ViewModel.PartDetailVisibility, Mode=OneWay}",
            "the one detail card is drawn only for a coil or a flatstock");
        StringAssert.Contains(markup, "{x:Bind ViewModel.DetailPartNumber, Mode=OneWay}", "the card names the part");
        StringAssert.Contains(
            markup,
            "{x:Bind ViewModel.DetailQuantityOnHand, Mode=OneWay}",
            "the card says how much of the part is on hand");
        StringAssert.Contains(
            markup,
            "{x:Bind ViewModel.DetailDescription, Mode=OneWay}",
            "the card carries the part's own description");
        StringAssert.Contains(
            markup,
            "{x:Bind ViewModel.QuantityAnsweredVisibility, Mode=OneWay}",
            "and the on-hand line it replaces is still the way every other part states its figure");
    }

    /// <summary>
    /// The parts are drawn as two bordered columns: Infor Visual's answer on the left and the WIP floor's on the
    /// right. A number both systems hold is two parts to this plant, so neither answer may be folded into the other.
    /// Each side wears its own colour, and a side with nothing to show gives its half to the other (owner direction,
    /// 2026-12-07).
    /// </summary>
    [TestMethod]
    public void UI_GenericRequestPartPageMarkupTests_ThePartsAreDrawnAsTwoBorderedColumnsBySystem()
    {
        var markup = ReadMarkup();
        var document = XDocument.Parse(markup);
        var grids = document.Descendants().Where(element => element.Name.LocalName == "GridView");

        var visual = grids.Single(element =>
            (string?)element.Attribute("ItemsSource") == "{x:Bind ViewModel.VisualCompletions}");
        var wip = grids.Single(element =>
            (string?)element.Attribute("ItemsSource") == "{x:Bind ViewModel.WipCompletions}");

        var visualPanel = visual.Ancestors().First(element => element.Name.LocalName == "Border");
        var wipPanel = wip.Ancestors().First(element => element.Name.LocalName == "Border");

        Assert.AreEqual(
            "{x:Bind ViewModel.VisualColumnIndex, Mode=OneWay}",
            (string?)visualPanel.Attribute("Grid.Column"),
            "Infor Visual's panel is the left column unless it is the only one left");
        Assert.AreEqual(
            "{x:Bind ViewModel.WipColumnIndex, Mode=OneWay}",
            (string?)wipPanel.Attribute("Grid.Column"),
            "and the floor's is the right column unless Visual has nothing to show");
        Assert.AreEqual(
            "{StaticResource GenericRequestVisualColumnBrush}",
            (string?)visualPanel.Attribute("BorderBrush"),
            "each side is outlined so it can be told apart at a glance");
        Assert.AreEqual(
            "{StaticResource GenericRequestWipColumnBrush}",
            (string?)wipPanel.Attribute("BorderBrush"),
            "with its own colour on each side");
        Assert.AreEqual(
            "{StaticResource GenericRequestPartVisualItemStyle}",
            (string?)visual.Attribute("ItemContainerStyle"),
            "Infor Visual's cards wear the green family");
        Assert.AreEqual(
            "{StaticResource GenericRequestPartWipItemStyle}",
            (string?)wip.Attribute("ItemContainerStyle"),
            "and the floor's wear the yellow family");
        Assert.IsFalse(
            markup.Contains("{x:Bind SourceDisplay}", StringComparison.Ordinal),
            "the column says which system supplied the card, so the card carries no source pill");
        StringAssert.Contains(
            markup,
            "{x:Bind OperationDisplay}",
            "a floor card says which operation the part stands at, because the sequence and the operation are one thing");
        StringAssert.Contains(
            markup,
            "{x:Bind QuantityDisplay}",
            "and every card states how much of it is on hand");
        StringAssert.Contains(
            markup,
            "ContinueVisible=\"{x:Bind ViewModel.ShowsContinue, Mode=OneWay}\"",
            "the Continue button is drawn only when a card click cannot be the way on");
    }

    /// <summary>
    /// The plant is asked when the requester is done, so the box reads on Enter and on losing focus, and the read in
    /// between draws a progress bar in the space the cards will fill (owner direction, 2026-12-07).
    /// </summary>
    [TestMethod]
    public void UI_GenericRequestPartPageMarkupTests_TheBoxReadsOnEnterOrFocusLossAndDrawsAProgressBar()
    {
        var markup = ReadMarkup();

        StringAssert.Contains(markup, @"KeyDown=""OnSearchKeyDown""", "Enter is one of the two moments the box reads");
        StringAssert.Contains(markup, @"LostFocus=""OnSearchLostFocus""", "and losing focus is the other");
        StringAssert.Contains(
            markup,
            "Visibility=\"{x:Bind ViewModel.SearchingVisibility, Mode=OneWay}\"",
            "the progress bar follows the read rather than sitting on screen");
        StringAssert.Contains(markup, "<ProgressBar", "the bar itself is drawn");
        StringAssert.Contains(markup, "IsIndeterminate=\"True\"", "as an indeterminate wait, because its length is unknown");
    }

    private static string ReadMarkup() =>
        File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), PagePath));
}
