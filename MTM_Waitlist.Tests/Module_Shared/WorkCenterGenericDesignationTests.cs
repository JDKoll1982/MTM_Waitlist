using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Shared.Models;
using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_Shared;

/// <summary>
/// The generic designation is a fact the store holds and the wizard reads, and no work centre is generic because a
/// build or a default said so (016-generic-wc-request-foundation, FR-001, FR-003).
/// </summary>
/// <remarks>
/// The designation itself is maintained on the work centre form and is covered by
/// <c>SetupWorkCenterGenericMarkupTests</c>. What is proved here is the other half of FR-001: the read the New
/// Request step already loads carries the designation, and a row nobody designated reports not generic rather than
/// falling into the generic flow.
/// </remarks>
[TestClass]
public sealed class WorkCenterGenericDesignationTests
{
    private static string Root => RepositoryPatternScan.FindRepositoryRoot();

    [TestMethod]
    public void Audit_WorkCenterGenericDesignationTests_AFreshCatalogRowIsNotGeneric()
    {
        var createSql = File.ReadAllText(Path.Combine(Root, "Database", "Tables", "13_setup_work_centers_catalog", "create.sql"));

        StringAssert.Contains(
            createSql,
            "is_generic TINYINT(1) NOT NULL DEFAULT 0",
            "a fresh install must leave every work centre at not generic (FR-003)");
    }

    [TestMethod]
    public void Audit_WorkCenterGenericDesignationTests_TheReadTheWizardUsesCarriesTheDesignation()
    {
        var getSql = File.ReadAllText(Path.Combine(Root, "Database", "StoredProcedures", "sp_setup_work_centers_get_all", "create.sql"));

        StringAssert.Contains(
            getSql,
            "is_generic",
            "the catalog read the New Request step loads must project the designation, or a generic work centre can never be recognised (FR-001, FR-005)");
    }

    [TestMethod]
    public void Audit_WorkCenterGenericDesignationTests_AnUndesignatedWorkCentreReportsNotGenericOnBothShapes()
    {
        Assert.IsFalse(new WorkCenterDetail().IsGeneric, "a detail built without a designation must not claim to be generic");
        Assert.IsFalse(new WorkCenterSelectionItem().IsGeneric, "a selection item built without a designation must not claim to be generic");
    }

    [TestMethod]
    public void Audit_WorkCenterGenericDesignationTests_TheDesignationTravelsOnBothShapes()
    {
        Assert.IsTrue(new WorkCenterDetail { IsGeneric = true }.IsGeneric);
        Assert.IsTrue(new WorkCenterSelectionItem { IsGeneric = true }.IsGeneric);
    }

    [TestMethod]
    public void Audit_WorkCenterGenericDesignationTests_AGenericCardHidesTheThreeJobRows()
    {
        // A generic work centre raises requests without a work order, so its card has no job, part or update to
        // report and must not print three rows of "None" (owner decision, 2026-12-01).
        Assert.IsTrue(new WorkCenterSelectionItem().ShowsAssignedJob, "an ordinary work centre still shows its job rows");
        Assert.IsFalse(new WorkCenterSelectionItem { IsGeneric = true }.ShowsAssignedJob);

        Assert.IsTrue(new SetupWorkCenter().ShowsAssignedJob, "an ordinary work centre still shows its job rows");
        Assert.IsFalse(new SetupWorkCenter { IsGeneric = true }.ShowsAssignedJob);
    }

    [TestMethod]
    public void Audit_WorkCenterGenericDesignationTests_ClearingTheDesignationAnnouncesTheCardChange()
    {
        // The designation is changed from the Add / Edit form on the same screen, so the card has to swap back to
        // its job rows without a reload (FR-004).
        var workCenter = new SetupWorkCenter { IsGeneric = true };
        var announced = new List<string?>();

        workCenter.PropertyChanged += (_, args) => announced.Add(args.PropertyName);
        workCenter.IsGeneric = false;

        CollectionAssert.Contains(
            announced,
            nameof(SetupWorkCenter.ShowsAssignedJob),
            "the card was not told that its job rows have come back");
    }

    [TestMethod]
    public void Audit_WorkCenterGenericDesignationTests_BothCardsDrawTheGenericStatementInPlaceOfTheRows()
    {
        foreach (var relativePath in new[]
        {
            "Module_Waitlist/Views/NewRequestWorkCenterPage.xaml",
            "Module_Setup/Views/SetupWorkCenterPage.xaml",
        })
        {
            var markup = File.ReadAllText(Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar)));

            StringAssert.Contains(
                markup,
                "Visibility=\"{x:Bind ShowsAssignedJob, Mode=OneWay, Converter={StaticResource BoolToVisibilityConverter}}\"",
                $"{relativePath} still draws the job, part and last-updated rows at a generic work centre");

            StringAssert.Contains(
                markup,
                "x:Uid=\"Shared_WorkCenter_GenericNoJobTitle\"",
                $"{relativePath} draws no generic statement where the rows were");

            // The badge is the one-glance statement that this card raises generic requests, and the two screens draw
            // the same card, so neither may lose it (owner direction, 2026-12-11).
            StringAssert.Contains(
                markup,
                "x:Uid=\"Shared_WorkCenter_GenericBadge\"",
                $"{relativePath} draws no generic badge beside the work centre's name");
        }
    }
}
