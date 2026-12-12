using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Models;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The glyph a part row draws says what kind of row it is, so a list of numbers can be scanned rather than read
/// line by line. It is a scan aid and never the only difference between two rows: the part number and the secondary
/// line stay the contract.
/// </summary>
[TestClass]
public sealed class GenericRequestPartGlyphsTests
{
    /// <summary>A welding operation is not a press, and the floor's two machine kinds are told apart by the name
    /// Infor Visual records for the operation.</summary>
    [TestMethod]
    public void Unit_GenericRequestPartGlyphsTests_AWeldingOperationDrawsTheRobotAndAnyOtherTheMachine()
    {
        Assert.AreEqual(
            GenericRequestPartGlyphs.Robot,
            GenericRequestPartGlyphs.For(Floor("90", "Lincoln Robotic Welder XHS-CM")),
            "an operation named a welder draws the robot");
        Assert.AreEqual(
            GenericRequestPartGlyphs.Machine,
            GenericRequestPartGlyphs.For(Floor("40", "Press Room 330 Ton Stamtec")),
            "a press is a machine");
        Assert.AreEqual(
            GenericRequestPartGlyphs.Machine,
            GenericRequestPartGlyphs.For(Floor("40", string.Empty)),
            "and an operation with no name recorded still draws the machine rather than nothing");
    }

    /// <summary>Flat stock is a sheet and a formed component is a component, read from the only words a part-level
    /// row carries that tell them apart.</summary>
    [TestMethod]
    public void Unit_GenericRequestPartGlyphsTests_AFlatStockPartDrawsTheSheetAndAFormedPartTheComponent()
    {
        Assert.AreEqual(
            GenericRequestPartGlyphs.Sheet,
            GenericRequestPartGlyphs.For(Part("21-28841-Blank", "Bracket-Mntg, Clad Bmpr Blank")),
            "a blank is a sheet");
        Assert.AreEqual(
            GenericRequestPartGlyphs.Sheet,
            GenericRequestPartGlyphs.For(Part("21-28841-Patch-1.25", "Clad Bmpr 1.25x1.25 Weld Patch")),
            "and so is a weld patch");
        Assert.AreEqual(
            GenericRequestPartGlyphs.Sheet,
            GenericRequestPartGlyphs.For(Part("PATCH-100", string.Empty)),
            "the number alone is enough when the description is blank");
        Assert.AreEqual(
            GenericRequestPartGlyphs.Component,
            GenericRequestPartGlyphs.For(Part("21-28841-006", "Bracket-Mntg, Clad Bmpr, LH")),
            "a bracket is a formed component");
        Assert.AreEqual(
            GenericRequestPartGlyphs.Component,
            GenericRequestPartGlyphs.For(Part(string.Empty, string.Empty)),
            "and a row carrying nothing to read still draws the component rather than nothing");
    }

    private static GenericRequestPartOption Floor(string operation, string operationName) =>
        new("21-28841-007", operationName, SequenceSource.WipFloor, Operation: operation, QuantityOnHand: 2m);

    private static GenericRequestPartOption Part(string partNumber, string description) =>
        new(partNumber, description, SequenceSource.VisualOwnPart, QuantityOnHand: 146m);
}
