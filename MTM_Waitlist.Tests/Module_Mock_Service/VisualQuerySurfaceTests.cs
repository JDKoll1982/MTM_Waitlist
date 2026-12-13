using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Mock.Service.Api;
using MTM_Waitlist.Mock.Service.ViewModels;

namespace MTM_Waitlist.Tests.Module_Mock_Service;

/// <summary>
/// Proves the WIP query surface's switch and its shape catalog.
/// </summary>
/// <remarks>
/// The switch is the only thing standing between a host that must not answer this surface and one that does,
/// so its parsing is asserted rather than assumed: the page, the log message and the deployed documentation
/// all say <c>MTM_WIP_QUERY_SURFACE=off</c>, and <c>bool.TryParse</c> does not accept that word.
/// </remarks>
[TestClass]
public sealed class VisualQuerySurfaceTests
{
    /// <summary>The disabling words, and the one spelling a person is most likely to type.</summary>
    [DataTestMethod]
    [DataRow("off")]
    [DataRow("OFF")]
    [DataRow("false")]
    [DataRow("False")]
    [DataRow("0")]
    [DataRow("no")]
    [DataRow(" off ")]
    public void IsEnabled_TreatsAnExplicitDisablingValueAsOff(string value) =>
        Assert.IsFalse(VisualQueryEndpoints.IsEnabled(value), $"'{value}' should disable the surface.");

    /// <summary>Everything else leaves the surface answering.</summary>
    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("on")]
    [DataRow("true")]
    [DataRow("1")]
    [DataRow("of")]
    public void IsEnabled_LeavesTheSurfaceOnForAnythingElse(string? value) =>
        Assert.IsTrue(VisualQueryEndpoints.IsEnabled(value), $"'{value ?? "<null>"}' should leave the surface on.");

    /// <summary>The page reports every identifier family the endpoints serve.</summary>
    [TestMethod]
    public void ViewModel_ListsEveryIdentifierFamily()
    {
        ServiceWipSurfaceViewModel viewModel = new(isEnabled: true);

        Assert.HasCount(VisualQueryFixtures.Values.Count, viewModel.Values);

        foreach (string kind in VisualQueryFixtures.Values.Keys)
        {
            Assert.IsTrue(
                viewModel.Values.Any(row => string.Equals(row.Name, kind, StringComparison.Ordinal)),
                $"The surface lists no row for '{kind}'.");
        }
    }

    /// <summary>The page reports every table shape the endpoints serve.</summary>
    [TestMethod]
    public void ViewModel_ListsEveryTableShape()
    {
        ServiceWipSurfaceViewModel viewModel = new(isEnabled: true);

        Assert.HasCount(VisualQueryFixtures.Tables.Count, viewModel.Tables);

        foreach (string shape in VisualQueryFixtures.Tables.Keys)
        {
            Assert.IsTrue(
                viewModel.Tables.Any(row => string.Equals(row.Name, shape, StringComparison.Ordinal)),
                $"The surface lists no row for '{shape}'.");
        }
    }

    /// <summary>Every row's cells line up with the columns it declares.</summary>
    [TestMethod]
    public void Fixtures_AlignEveryRowWithItsColumns()
    {
        foreach (KeyValuePair<string, VisualQueryContracts.TablePayload> table in VisualQueryFixtures.Tables)
        {
            foreach (IReadOnlyList<string> row in table.Value.Rows)
            {
                Assert.AreEqual(
                    table.Value.Columns.Count,
                    row.Count,
                    $"'{table.Key}' has a row with {row.Count} cells for {table.Value.Columns.Count} columns.");
            }
        }
    }

    /// <summary>The disabled state is what the page shows when the switch is off.</summary>
    [TestMethod]
    public void ViewModel_ReportsDisabledState()
    {
        Assert.IsTrue(new ServiceWipSurfaceViewModel(isEnabled: false).IsDisabled);
        Assert.IsFalse(new ServiceWipSurfaceViewModel(isEnabled: true).IsDisabled);
    }
}
