using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_GenericRequest.Views;

/// <summary>
/// The details step asks how many, and only the two questions an Item's own declaration requires a person to answer:
/// the reason a wrong material is being brought, and the skid count a returning pickup's card draws.
/// </summary>
/// <remarks>
/// Read as markup rather than by activating the page, because the suite runs headless. The retired description box is
/// the absence that matters: a later edit that put it back would ask a handler's question again without anyone
/// noticing. The two new boxes are the opposite case — a question the queue's declaration marks required would
/// otherwise be raised with nothing in it.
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
    /// The two questions the queue's declarations need a person to answer are on this step, each drawn only for the
    /// Items that declare them.
    /// </summary>
    [TestMethod]
    public void UI_GenericRequestDetailsPageMarkupTests_TheDeclaredQuestions_AreAskedOnlyForTheItemsThatDeclareThem()
    {
        var markup = ReadMarkup();

        StringAssert.Contains(markup, "{x:Bind ViewModel.Reason, Mode=TwoWay", "the wrong-material reason is asked here");
        StringAssert.Contains(
            markup,
            "Visibility=\"{x:Bind ViewModel.ReasonVisibility, Mode=OneWay}\"",
            "and only when the Item declares it, which the step's own view model decides");

        StringAssert.Contains(markup, "{x:Bind ViewModel.SkidCount, Mode=TwoWay", "the returning pickups ask the skid count");
        StringAssert.Contains(
            markup,
            "Visibility=\"{x:Bind ViewModel.SkidCountVisibility, Mode=OneWay}\"",
            "and only when the Item's card draws that cell");
    }

    private static string ReadMarkup() =>
        File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), PagePath));
}
