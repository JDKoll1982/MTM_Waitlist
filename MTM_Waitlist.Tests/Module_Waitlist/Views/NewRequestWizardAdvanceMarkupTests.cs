using System.Text.RegularExpressions;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_Waitlist.Views;

/// <summary>
/// The advance gesture of the New Request wizard's choice steps. Picking a work centre, a category or a dunnage
/// part has always moved the flow on, so those steps never also asked for a Continue; the Item and
/// additional-details steps now work the same way — an Item tile click is the advance, and on the details step a
/// listed answer advances when it is picked and a typed answer when Enter is pressed. A Continue button
/// re-appearing on either step puts a redundant second action back in front of the person.
/// </summary>
/// <remarks>
/// Read as markup rather than by activating the pages: the wizard's pages live in the WinUI application project,
/// which this suite deliberately does not reference because it runs headless.
/// </remarks>
[TestClass]
public sealed class NewRequestWizardAdvanceMarkupTests
{
    /// <summary>The wizard steps whose way out is the choice itself rather than a button of their own.</summary>
    private static readonly string[] s_choiceSteps =
    [
        "NewRequestWorkCenterPage.xaml",
        "NewRequestItemPage.xaml",
        "NewRequestDetailsPage.xaml",
        "NewRequestDunnagePage.xaml",
    ];

    [TestMethod]
    public void UI_NewRequestWizardAdvanceMarkupTests_ChoiceSteps_DeclareNoContinueButton()
    {
        foreach (var step in s_choiceSteps)
        {
            var markup = ReadMarkup(step);

            Assert.IsFalse(
                Regex.IsMatch(markup, @"Command=""\{x:Bind ViewModel\.ContinueCommand\}"""),
                $"{step} still offers a Continue button, so the step asks for an action its choice already performs.");
        }
    }

    /// <summary>
    /// The category step's Continue exists only beside the description the Other category asks for, matching the
    /// generic request's category step; every other category still advances on its card's click.
    /// </summary>
    [TestMethod]
    public void UI_NewRequestWizardAdvanceMarkupTests_CategoryStep_ContinueAppearsOnlyForTheOtherDescription()
    {
        var markup = ReadMarkup("NewRequestJobTypePage.xaml");

        Assert.IsTrue(
            Regex.IsMatch(markup, @"Command=""\{x:Bind ViewModel\.ContinueCommand\}"""),
            "The Other category needs a Continue button beside its description.");
        Assert.IsTrue(
            Regex.IsMatch(markup, @"Visibility=""\{x:Bind ViewModel\.ShowsContinue, Mode=OneWay\}"""),
            "And the button is shown only when the chosen category asks a question here.");
        Assert.IsTrue(
            Regex.IsMatch(markup, @"Text=""\{x:Bind ViewModel\.Description, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged\}"""),
            "The step collects the description the Other category asks for.");
        Assert.IsTrue(
            Regex.IsMatch(markup, @"KeyDown=""OnDescriptionKeyDown"""),
            "Enter in the description leaves for the review step.");
    }

    [TestMethod]
    public void UI_NewRequestWizardAdvanceMarkupTests_ItemStep_AdvanceIsWiredToTheTileClick()
    {
        var markup = ReadMarkup("NewRequestItemPage.xaml");

        Assert.IsTrue(
            Regex.IsMatch(markup, @"IsItemClickEnabled=""True"""),
            "The Item grid must raise item clicks, which is what moves this step on.");
        Assert.IsTrue(
            Regex.IsMatch(markup, @"ItemClick=""\w+"""),
            "The Item grid must have its click handler wired, or the step has no way out at all.");
    }

    [TestMethod]
    public void UI_NewRequestWizardAdvanceMarkupTests_DetailsStep_TypedAnswerAdvancesOnEnter()
    {
        var markup = ReadMarkup("NewRequestDetailsPage.xaml");

        Assert.IsTrue(
            Regex.IsMatch(markup, @"KeyDown=""\w+"""),
            "The typed answer needs a key handler: Enter is the way out of this step.");
        Assert.IsTrue(
            Regex.IsMatch(markup, @"AcceptsReturn=""False"""),
            "Enter moves the step on, so it must not also be a line break inside the answer.");
    }

    [TestMethod]
    public void UI_NewRequestWizardAdvanceMarkupTests_DetailsStep_ListedAnswerAdvancesWhenItIsPicked()
    {
        var markup = ReadMarkup("NewRequestDetailsPage.xaml");

        // The listed answer is a list of cards (FR-021), so picking one is a click on a card rather than a
        // selection change on a drop-down — the way out of the step is the same, the gesture that takes it is not.
        Assert.IsTrue(
            Regex.IsMatch(markup, @"ItemClick=""\w+"""),
            "The listed answer needs its click handler wired: picking one is the way out of this step.");
    }

    /// <summary>
    /// The result step's duplicate face offers no way to raise the request the guard just refused: the refusal is
    /// the end of that request, not a question with a second, permissive answer.
    /// </summary>
    [TestMethod]
    public void UI_NewRequestWizardAdvanceMarkupTests_ResultStep_OffersNoWayToRaiseARefusedDuplicate()
    {
        var markup = ReadMarkup("NewRequestResultPage.xaml");

        Assert.IsFalse(
            markup.Contains("ContinueDuplicate", StringComparison.Ordinal),
            "The result page must not offer an action that raises a request the duplicate guard refused.");
    }

    private static string ReadMarkup(string fileName)
    {
        var path = Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), "Module_Waitlist", "Views", fileName);

        Assert.IsTrue(File.Exists(path), $"The wizard markup was not found at '{path}'.");

        return File.ReadAllText(path);
    }
}
