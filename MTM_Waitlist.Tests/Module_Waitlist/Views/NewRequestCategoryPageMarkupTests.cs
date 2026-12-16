using System.Text.RegularExpressions;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_Waitlist.Views;

/// <summary>
/// The New Request Category step is drawn the way the generic flow's choice steps are: one card per category on the
/// shared glowing card, an accent outline on the chosen card, and a click that chooses rather than the grid's own
/// selection.
/// </summary>
/// <remarks>
/// Read as markup rather than by activating the page, because the wizard's pages live in the WinUI application
/// project, which this suite deliberately does not reference. The two category steps are read by matching tests so
/// neither can drift away from the other.
/// </remarks>
[TestClass]
public sealed class NewRequestCategoryPageMarkupTests
{
    [TestMethod]
    public void UI_NewRequestCategoryPageMarkupTests_Cards_AreClickedRatherThanSelectedByTheGrid()
    {
        var markup = ReadMarkup();

        StringAssert.Contains(markup, @"SelectionMode=""None""", "the grid keeps no selection of its own");
        StringAssert.Contains(markup, @"IsItemClickEnabled=""True""", "a click is the choice");
        StringAssert.Contains(
            markup,
            @"ItemClick=""JobTypeGridView_ItemClick""",
            "the click is handled so the card's own flag decides the outline");
        StringAssert.Contains(
            markup,
            @"ItemContainerStyle=""{StaticResource GenericRequestCardItemStyle}""",
            "the cards wear the shared glowing card the generic flow's choice lists wear");
    }

    [TestMethod]
    public void UI_NewRequestCategoryPageMarkupTests_TheCards_DrawAGlyphBesideTheNameLikeTheGenericItemStep()
    {
        var markup = ReadMarkup();

        Assert.IsTrue(
            Regex.IsMatch(markup, @"Glyph=""\{Binding IconGlyph\}"""),
            "the card draws its category's glyph, the way the generic flow's item cards do");
        Assert.IsTrue(
            Regex.IsMatch(markup, @"Text=""\{Binding Summary\}"""),
            "the option count stays the card's caption");
    }

    [TestMethod]
    public void UI_NewRequestCategoryPageMarkupTests_TheChosenCard_CarriesTheSameAccentOutlineAsTheGenericStep()
    {
        var markup = ReadMarkup();

        Assert.IsTrue(
            Regex.IsMatch(
                markup,
                @"Visibility=""\{Binding IsSelected, Mode=OneWay, Converter=\{StaticResource BoolToVisibilityConverter\}\}"""),
            "the outline follows the card's own IsSelected");
        StringAssert.Contains(
            markup,
            "{ThemeResource SystemControlHighlightAccentBrush}",
            "the outline is the accent the generic step's chosen card draws");
    }

    [TestMethod]
    public void UI_NewRequestCategoryPageMarkupTests_TheCards_SizeThemselvesLikeTheGenericCategoryGrid()
    {
        var markup = ReadMarkup();

        StringAssert.Contains(
            markup,
            @"shared:CardGridSizing.MaximumColumns=""4""",
            "the four categories are drawn across one row, as the generic flow's category step spans its row");
        StringAssert.Contains(
            markup,
            @"shared:CardGridSizing.MinimumCardWidth=""220""",
            "the cards wrap to the width they are given, through the same sizing behaviour");
        StringAssert.Contains(markup, "<ItemsWrapGrid", "the cards wrap rather than forming one column");
    }

    [TestMethod]
    public void UI_NewRequestCategoryPageMarkupTests_AClickedCard_ChoosesTheCategoryOnThePageCodeBehind()
    {
        var codeBehind = File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), CodeBehindPath));

        StringAssert.Contains(
            codeBehind,
            "ViewModel.SelectFromItem(",
            "the click must reach the view model, which marks the card and moves the flow on");

        var viewModel = File.ReadAllText(Path.Combine(
            RepositoryPatternScan.FindRepositoryRoot(),
            @"MTM_Waitlist.Waitlist.NewRequest\ViewModels\NewRequestJobTypeViewModel.cs"));

        StringAssert.Contains(
            viewModel,
            "private void SelectOption(",
            "the choice itself is the view model's, so the page only hands the clicked card over");
    }

    [TestMethod]
    public void UI_NewRequestCategoryPageMarkupTests_TheContinueButton_AppearsOnlyBesideTheDescriptionTheOtherCategoryAsks()
    {
        var markup = ReadMarkup();

        StringAssert.Contains(
            markup,
            @"Visibility=""{x:Bind ViewModel.ShowsContinue, Mode=OneWay}""",
            "Continue appears only when the chosen category asks a question here");
        StringAssert.Contains(
            markup,
            @"Text=""{x:Bind ViewModel.Description, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}""",
            "the Other category collects its description on this step, as the generic flow does");
        StringAssert.Contains(
            markup,
            @"KeyDown=""OnDescriptionKeyDown""",
            "Enter in the description leaves for the review step");
    }

    private static string ReadMarkup() =>
        File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), PagePath));

    private const string PagePath = @"Module_Waitlist\Views\NewRequestJobTypePage.xaml";

    private const string CodeBehindPath = @"Module_Waitlist\Views\NewRequestJobTypePage.xaml.cs";
}
