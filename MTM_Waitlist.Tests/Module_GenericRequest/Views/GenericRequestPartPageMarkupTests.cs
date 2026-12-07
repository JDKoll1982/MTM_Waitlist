using System.Xml.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_GenericRequest.Views;

/// <summary>
/// The part step puts the sequences the part stands at beneath the part number box, one card each, and every card
/// says where that sequence is inventoried.
/// </summary>
/// <remarks>
/// Read as markup rather than by activating the page, because the suite runs headless. The order of the two elements
/// is the contract here: the sequences used to sit in a column beside the search box, and the requester read them as a
/// list rather than as the set of choices they are.
/// </remarks>
[TestClass]
public sealed class GenericRequestPartPageMarkupTests
{
    private const string PagePath = @"MTM_Waitlist.GenericRequest\Views\GenericRequestPartPage.xaml";

    private const string ResourcePath = @"MTM_Waitlist.GenericRequest\Strings\en-us\Resources.resw";

    private static readonly XNamespace s_xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [TestMethod]
    public void UI_GenericRequestPartPageMarkupTests_TheSequences_AreBeneathThePartNumberBox()
    {
        var markup = ReadMarkup();

        var searchBox = markup.IndexOf("<TextBox", StringComparison.Ordinal);
        var sequences = markup.IndexOf("ItemsSource=\"{x:Bind ViewModel.Sequences}\"", StringComparison.Ordinal);

        Assert.IsTrue(searchBox >= 0, "the part number box must still be on the page");
        Assert.IsTrue(sequences > searchBox, "the sequences must follow the part number box, not sit beside it");
        Assert.IsFalse(
            markup.Contains("<AutoSuggestBox", StringComparison.Ordinal),
            "the box draws no list of its own: the cards beneath it are the suggestions");

        var cardGrid = XDocument.Parse(markup)
            .Descendants()
            .Single(element => (string?)element.Attribute("ItemsSource") == "{x:Bind ViewModel.Sequences}");

        Assert.AreEqual(
            "StackPanel",
            cardGrid.Parent?.Name.LocalName,
            "the card grid stacks under the part number box rather than sitting in a column beside it");
        Assert.IsNull(
            cardGrid.Parent?.Attribute("Orientation"),
            "that stack is vertical, which is what puts the sequences below the box");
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

    [TestMethod]
    public void UI_GenericRequestPartPageMarkupTests_EachSequence_IsItsOwnCard()
    {
        var markup = ReadMarkup();

        StringAssert.Contains(markup, "<ItemsWrapGrid", "the cards wrap rather than stacking in one list column");
        StringAssert.Contains(
            markup,
            "shared:CardGridSizing.MinimumCardWidth",
            "the cards size themselves like every other card grid");
        StringAssert.Contains(markup, @"ItemClick=""OnSequenceClicked""", "clicking a card is how its quantity is read");
        StringAssert.Contains(markup, @"{x:Bind Sequence}", "each card is titled by its sequence number");
        StringAssert.Contains(
            markup,
            "{x:Bind InventoriedWith}",
            "each card says which systems hold the sequence");
        Assert.IsFalse(
            markup.Contains("{x:Bind SourcesDisplay}", StringComparison.Ordinal),
            "the inventoried-with line replaces the old source line rather than sitting beside it");
    }

    [TestMethod]
    public void UI_GenericRequestPartPageMarkupTests_ACoilOrFlatstock_DrawsTheDetailCardInsteadOfTheSequences()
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
            "{x:Bind ViewModel.SequenceSectionVisibility, Mode=OneWay}",
            "the sequence choices give way to the card, so a coil is never asked for a sequence");
    }

    /// <summary>
    /// The parts are drawn as two columns: Infor Visual's answer on the left and the WIP floor's on the right. A
    /// number both systems hold is two parts to this plant, so neither answer may be folded into the other, and the
    /// column itself says which system supplied the card (owner direction, 2026-12-07).
    /// </summary>
    [TestMethod]
    public void UI_GenericRequestPartPageMarkupTests_ThePartsAreDrawnAsTwoColumnsBySystem()
    {
        var markup = ReadMarkup();
        var grids = XDocument.Parse(markup).Descendants().Where(element => element.Name.LocalName == "GridView");

        var visual = grids.Single(element =>
            (string?)element.Attribute("ItemsSource") == "{x:Bind ViewModel.VisualCompletions}");
        var wip = grids.Single(element =>
            (string?)element.Attribute("ItemsSource") == "{x:Bind ViewModel.WipCompletions}");

        Assert.AreEqual("0", (string?)visual.Parent?.Attribute("Grid.Column"), "Infor Visual's parts are the left column");
        Assert.AreEqual("1", (string?)wip.Parent?.Attribute("Grid.Column"), "the WIP application's parts are the right column");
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

    private static string ReadMarkup() =>
        File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), PagePath));
}
