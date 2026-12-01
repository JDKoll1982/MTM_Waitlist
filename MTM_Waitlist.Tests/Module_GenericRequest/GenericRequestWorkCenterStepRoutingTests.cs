using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// Going Back from a generic request's first question asks for a different work centre, and answers it on the
/// wizard's own work-centre step rather than on a selection screen of the generic flow (owner decision, 2026-12-01).
/// </summary>
/// <remarks>
/// The navigator lives in the application project, which this headless suite deliberately does not reference, so the
/// check reads its source. What it pins is the routing table's entry for the work centre and the state the wizard's
/// step needs: that step refuses to load without a <c>NewRequestFlowState</c>, and bounces straight back, so handing
/// it the draft would turn Back into a no-op rather than a selection screen.
/// </remarks>
[TestClass]
public sealed class GenericRequestWorkCenterStepRoutingTests
{
    private const string NavigatorPath = "Services/GenericRequestNavigator.cs";

    private static string Root => RepositoryPatternScan.FindRepositoryRoot();

    [TestMethod]
    public void Audit_GenericRequestWorkCenterStepRoutingTests_TheWorkCenterStepIsTheWizardsOwnStep()
    {
        StringAssert.Contains(
            Read(),
            "GenericRequestStep.WorkCenter => NewRequestStepRoutes.WorkCenter",
            "Back from the first question no longer lands on the wizard's work-centre step, so the request flow "
                + "shows its own second selection screen.");
    }

    [TestMethod]
    public void Audit_GenericRequestWorkCenterStepRoutingTests_TheWizardStepIsHandedTheStateItNeeds()
    {
        var source = Read();

        StringAssert.Contains(
            source,
            "new NewRequestFlowState { Building = Draft.Building }",
            "the wizard's work-centre step is given something other than its own state, and it leaves the screen "
                + "when it cannot read one, so Back would do nothing.");

        StringAssert.Contains(
            source,
            "step == GenericRequestStep.WorkCenter",
            "every step is handed the same parameter, so either the wizard's step or the flow's own steps receive "
                + "a parameter they cannot read.");
    }

    private static string Read()
    {
        var path = Path.Combine(Root, NavigatorPath.Replace('/', Path.DirectorySeparatorChar));

        Assert.IsTrue(File.Exists(path), $"the file this audit reads is not where it was: {path}");

        return File.ReadAllText(path);
    }
}
