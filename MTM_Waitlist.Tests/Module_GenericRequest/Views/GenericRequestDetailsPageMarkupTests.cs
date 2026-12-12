using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_GenericRequest.Views;

/// <summary>
/// The details step asks how many, and only the question an Item's own declaration requires a person to answer: the
/// reason a wrong material is being brought.
/// </summary>
/// <remarks>
/// Read as markup rather than by activating the page, because the suite runs headless. The retired description box is
/// the absence that matters, and so is the skid box: the one figure this step asks for is the count a returning
/// pickup's card draws, so asking it a second time in a second box was asking the same question twice (owner
/// direction, 2026-12-11).
/// </remarks>
[TestClass]
public sealed class GenericRequestDetailsPageMarkupTests
{
    private const string PagePath = @"MTM_Waitlist.GenericRequest\Views\GenericRequestDetailsPage.xaml";

    [TestMethod]
    public void UI_GenericRequestDetailsPageMarkupTests_TheStep_AsksHowManyAndDrawsNoDescriptionBox()
    {
        var markup = ReadMarkup();

        StringAssert.Contains(markup, "NumberBox", "the step still asks how many");
        StringAssert.Contains(markup, "{x:Bind ViewModel.Quantity, Mode=TwoWay}", "the quantity is the step's answer");
        Assert.IsFalse(
            markup.Contains("GenericRequest_Details_Description", StringComparison.Ordinal),
            "the retired description box is gone, not left unbound on the page");
    }

    /// <summary>
    /// The one question the queue's declarations need a person to answer is on this step, drawn only for the Items
    /// that declare it. The skid box is gone, because the figure the step already asks for is that count.
    /// </summary>
    [TestMethod]
    public void UI_GenericRequestDetailsPageMarkupTests_TheDeclaredQuestion_IsAskedOnlyForTheItemsThatDeclareIt()
    {
        var markup = ReadMarkup();

        StringAssert.Contains(markup, "{x:Bind ViewModel.Reason, Mode=TwoWay", "the wrong-material reason is asked here");
        StringAssert.Contains(
            markup,
            "Visibility=\"{x:Bind ViewModel.ReasonVisibility, Mode=OneWay}\"",
            "and only when the Item declares it, which the step's own view model decides");

        Assert.IsFalse(
            markup.Contains("GenericRequest_Details_Skids", StringComparison.Ordinal),
            "the second box that asked for a skid count is gone: the step's one figure covers it");
        StringAssert.Contains(
            markup,
            "{x:Bind ViewModel.Quantity, Mode=TwoWay}",
            "and the figure the step does ask for is still its answer");
    }

    private static string ReadMarkup() =>
        File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), PagePath));
}
