using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.Services;

namespace MTM_Waitlist.Tests.Module_Setup.Services;

[TestClass]
public sealed class DunnageNotesMatcherTests
{
    private static readonly SetupDunnagePart[] s_parts =
    [
        new() { Id = "19", PartNumber = "Short Gaylords", WaitlistName = "Short Gaylords (>36 Inches)", DunnageTypeName = "Gaylords / Bulk Bins" },
        new() { Id = "21", PartNumber = "Tall Gaylords", WaitlistName = "Tall Gaylords  (<36 Inches)", DunnageTypeName = "Gaylords / Bulk Bins" },
        new() { Id = "109", PartNumber = "40 x 48 Skids", WaitlistName = "40 x 48 Skids", DunnageTypeName = "Skids" },
    ];

    [TestMethod]
    public void Service_DunnageNotesMatcherTests_ConfiguredAlias_OffersTheAliasedPartAndTheOtherPartsOfTheType()
    {
        var matches = DunnageNotesMatcher.Match(
            s_parts,
            [new SetupDunnageAlias { Id = 1, DunnagePartId = 19, Alias = "HALF gaylord" }],
            [new SetupWorkOrderNote("Operation 20 note", "Packing Plan: 300 pcs per HALF gaylord (Per customer)")]);

        Assert.AreEqual(2, matches.Count, "The aliased part and the other part of the same dunnage type are both candidates.");
        var shortMatch = matches.Single(match => match.Part.Id == "19").Matches.Single();
        Assert.AreEqual("Alias", shortMatch.MatchKind);
        Assert.AreEqual("HALF gaylord", shortMatch.MatchedText);
        Assert.AreEqual("Operation 20 note", shortMatch.NoteSourceLabel);

        var tallMatch = matches.Single(match => match.Part.Id == "21").Matches.Single();
        Assert.AreEqual("Dunnage type", tallMatch.MatchKind);
    }

    [TestMethod]
    public void Service_DunnageNotesMatcherTests_PunctuationDigitSpacingAndPlural_StillFindThePart()
    {
        var matches = DunnageNotesMatcher.Match(
            s_parts,
            Array.Empty<SetupDunnageAlias>(),
            [new SetupWorkOrderNote("Operation 10 note", "Use 40X48 Size Skid on the line")]);

        Assert.AreEqual(1, matches.Count);
        Assert.AreEqual("109", matches[0].Part.Id);
        Assert.AreEqual("Part number", matches[0].Matches.Single().MatchKind);
    }

    [TestMethod]
    public void Service_DunnageNotesMatcherTests_WaitlistNameWithoutQualifier_MatchesSingularNoteWord()
    {
        var matches = DunnageNotesMatcher.Match(
            s_parts,
            Array.Empty<SetupDunnageAlias>(),
            [new SetupWorkOrderNote("Work order note", "Pack in a short gaylord")]);

        Assert.IsTrue(matches.Any(match => match.Part.Id == "19"));
    }

    [TestMethod]
    public void Service_DunnageNotesMatcherTests_NoTermInTheNote_ReturnsNoCandidates()
    {
        var matches = DunnageNotesMatcher.Match(
            s_parts,
            Array.Empty<SetupDunnageAlias>(),
            [new SetupWorkOrderNote("Operation 20 note", "Inspection Plan ID: 0003227")]);

        Assert.AreEqual(0, matches.Count);
    }

    [TestMethod]
    public void Service_DunnageNotesMatcherTests_NoteLinesAreReportedSeparatelyAndLabelTheSource()
    {
        var matches = DunnageNotesMatcher.Match(
            s_parts,
            [new SetupDunnageAlias { Id = 1, DunnagePartId = 19, Alias = "HALF gaylord" }],
            [
                new SetupWorkOrderNote("Work order note", "Packing Plan: HALF gaylord"),
                new SetupWorkOrderNote("Operation 20 note", "Use 40 x 48 Skids"),
            ]);

        // One row per part: the aliased part is listed once with the line that named it, and the skid part once
        // with the operation note it came from.
        var shortGaylordMatches = matches.Where(match => match.Part.Id == "19").ToArray();
        Assert.AreEqual(1, shortGaylordMatches.Length);
        Assert.AreEqual("Work order note", shortGaylordMatches[0].Matches.Single().NoteSourceLabel);
        Assert.AreEqual(1, matches.Count(match => match.Part.Id == "109" && match.Matches.Any(m => m.NoteSourceLabel == "Operation 20 note")));
    }
}
