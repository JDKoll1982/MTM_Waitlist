using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_GenericRequest.Views;

/// <summary>
/// The category page is drawn the way the work center page is: one card per choice, an accent outline on the chosen
/// card, and a click that chooses rather than the grid's own selection.
/// </summary>
/// <remarks>
/// Read as markup rather than by activating the page, because the suite runs headless. The bindings are the contract:
/// a card whose outline followed the grid's selection instead of its own flag would lose the choice when the list is
/// reloaded, which is the defect this holds shut.
/// </remarks>
[TestClass]
public sealed class GenericRequestCategoryPageMarkupTests
{
    private const string GenericPagePath = @"MTM_Waitlist.GenericRequest\Views\GenericRequestCategoryPage.xaml";

    private const string CodeBehindPath = @"MTM_Waitlist.GenericRequest\Views\GenericRequestCategoryPage.xaml.cs";

    [TestMethod]
    public void UI_GenericRequestCategoryPageMarkupTests_Cards_AreClickedRatherThanSelectedByTheGrid()
    {
        var markup = ReadMarkup();

        StringAssert.Contains(markup, @"SelectionMode=""None""", "the grid keeps no selection of its own");
        StringAssert.Contains(markup, @"IsItemClickEnabled=""True""", "a click is the choice");
        StringAssert.Contains(
            markup,
            @"ItemClick=""CategoryGridView_ItemClick""",
            "the click is handled so the card's own flag decides the outline");
    }

    [TestMethod]
    public void UI_GenericRequestCategoryPageMarkupTests_TheChosenCard_DrawsNoChosenState()
    {
        var markup = ReadMarkup();

        // The click leaves the step, so there is no moment at which a chosen card is on screen. A card that drew a
        // chosen state would be a control nobody can see the benefit of, and a second place the choice is recorded.
        Assert.IsFalse(
            markup.Contains("IsSelected", StringComparison.Ordinal),
            "no card draws a chosen state: the click leaves before one could be seen");
        Assert.IsFalse(
            markup.Contains("SystemControlHighlightAccentBrush", StringComparison.Ordinal),
            "and the accent outline that drew it is gone with it");
    }

    [TestMethod]
    public void UI_GenericRequestCategoryPageMarkupTests_TheContinueButton_AppearsOnlyBesideTheDescriptionTheOtherCategoryAsks()
    {
        var markup = ReadMarkup();

        StringAssert.Contains(
            markup,
            @"ContinueVisible=""{x:Bind ViewModel.ShowsContinue, Mode=OneWay}""",
            "the card is the way on, so Continue appears only for the category that asks a question here");
        StringAssert.Contains(
            markup,
            @"Text=""{x:Bind ViewModel.Description, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}""",
            "and that question is the description the step collects");
        StringAssert.Contains(
            markup,
            @"KeyDown=""OnDescriptionKeyDown""",
            "Enter in the description is the description, so it leaves for the review");
    }

    [TestMethod]
    public void UI_GenericRequestCategoryPageMarkupTests_TheCards_SizeThemselvesLikeTheWorkCenterGrid()
    {
        var markup = ReadMarkup();

        StringAssert.Contains(
            markup,
            "shared:CardGridSizing.MinimumCardWidth",
            "the cards wrap to the width they are given, through the same sizing behaviour the work center grid uses");
        StringAssert.Contains(markup, "<ItemsWrapGrid", "the cards wrap rather than forming one column");
    }

    [TestMethod]
    public void UI_GenericRequestCategoryPageMarkupTests_AClickedCard_ChoosesTheCategoryOnThePageCodeBehind()
    {
        var codeBehind = File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), CodeBehindPath));

        StringAssert.Contains(
            codeBehind,
            "ViewModel.SelectFromItem(",
            "the click must reach the view model, which marks the card and notifies Continue");

        var viewModel = File.ReadAllText(Path.Combine(
            RepositoryPatternScan.FindRepositoryRoot(),
            @"MTM_Waitlist.GenericRequest\ViewModels\GenericRequestCategoryViewModel.cs"));

        StringAssert.Contains(
            viewModel,
            "private void SelectCategory(",
            "choosing the category is the view model's, so the page only hands the clicked card over");
    }

    private static string ReadMarkup() =>
        File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), GenericPagePath));
}
