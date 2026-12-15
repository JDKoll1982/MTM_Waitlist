using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Services;

namespace MTM_Waitlist.Tests.Services;

/// <summary>
/// The substitute picker maps a Setup dunnage part onto the waitlist wizard's value, carrying the waitlist name and
/// never showing the raw part number.
/// </summary>
[TestClass]
public sealed class DunnageSubstitutePickerTests
{
    [TestMethod]
    public void Service_DunnageSubstitutePickerTests_MapCarriesTheWaitlistFieldsAndShowsTheWaitlistName()
    {
        var setupPart = new SetupDunnagePart
        {
            Id = "p1",
            TypeId = "t1",
            PartNumber = "DN-STL-4",
            DisplayName = "DN-STL-4",
            WaitlistItem = true,
            WaitlistName = "  Steel Rack  ",
        };

        var mapped = DunnageSubstitutePicker.Map(setupPart);

        Assert.IsTrue(mapped.WaitlistItem);
        Assert.AreEqual("Steel Rack", mapped.WaitlistName);
        Assert.AreEqual("Steel Rack", mapped.WaitlistDisplayName);
        Assert.AreEqual("Steel Rack · substitute", mapped.Summary);
        Assert.AreEqual("DN-STL-4", mapped.PartNumber, "The part number stays the internal identity.");
        Assert.IsFalse(mapped.Summary.Contains("DN-STL-4", StringComparison.Ordinal), "The secondary line never shows the raw part number.");
    }

    [TestMethod]
    public void Service_DunnageSubstitutePickerTests_SummaryOfANonWaitlistPartNeverFallsBackToThePartNumber()
    {
        var mapped = DunnageSubstitutePicker.Map(new SetupDunnagePart
        {
            Id = "p2",
            PartNumber = "DN-BOX-2",
            DisplayName = "DN-BOX-2",
            WaitlistItem = true,
            WaitlistName = string.Empty,
        });

        Assert.AreEqual("Substitute", mapped.Summary);
        Assert.IsFalse(mapped.Summary.Contains("DN-BOX-2", StringComparison.Ordinal));
    }
}
