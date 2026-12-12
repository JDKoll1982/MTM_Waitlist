using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Waitlist.Models;
using MTM_Waitlist.Module_Waitlist.Services;

namespace MTM_Waitlist.Tests.Module_Waitlist;

/// <summary>
/// A generic request's card draws one cell per fact: the Item's declared cell when its answer carries the value,
/// and the generic part fallback only for the facts the Item does not declare a cell for (owner direction,
/// 2026-12-07).
/// </summary>
/// <remarks>
/// A work-order request resolves its declared cells from the job. A generic request has no job, so the values come
/// from the answers it recorded under the declared labels — which is why the same fact can arrive from two places
/// and must not be drawn twice.
/// </remarks>
[TestClass]
public sealed class GenericRequestDeclaredCellsTests
{
    [TestMethod]
    public void Unit_GenericRequestDeclaredCellsTests_ADeclaredPartCell_IsNotDuplicateByTheGenericFallback()
    {
        var request = GenericRequest(
            "deliver-flatstock",
            new Dictionary<string, string>
            {
                ["Part"] = "12345-01",
                ["Quantity"] = "2",
                ["part.number"] = "12345-01",
                ["part.sequence"] = "20",
                ["part.quantityOnHand"] = "12",
            });

        var order = WaitlistSessionOrderFactory.CreateSessionOrder(request, declaration: Declaration("deliver-flatstock"));

        Assert.AreEqual(
            1,
            order.Cells.Count(cell => string.Equals(cell.Value, "12345-01", StringComparison.Ordinal)),
            "the part is drawn once, by the cell the Item declares for it");
        Assert.IsFalse(
            order.Cells.Any(cell => cell.Label.Contains("On hand", StringComparison.OrdinalIgnoreCase)),
            "the Item's own Quantity cell carries the figure, so the fallback's on-hand cell is not added as well");
    }

    [TestMethod]
    public void Unit_GenericRequestDeclaredCellsTests_AReturningPickup_DrawsTheDeclaredCellsFromItsOwnAnswers()
    {
        var request = GenericRequest(
            "pickup-fg",
            new Dictionary<string, string>
            {
                ["Part"] = "12345-01",
                ["Part Type"] = "Stamped Part",
                ["# of Skids"] = "3",
                ["part.number"] = "12345-01",
                ["part.quantityOnHand"] = "12",
            });

        var order = WaitlistSessionOrderFactory.CreateSessionOrder(request, declaration: ReturningPickupDeclaration());

        Assert.AreEqual(
            "Stamped Part",
            order.Cells.Single(cell => cell.Label == "Part Type").Value,
            "the plant's classification word reaches the card through the request's own answers");
        Assert.AreEqual(
            "3",
            order.Cells.Single(cell => cell.Label == "# of Skids").Value,
            "and so does the count the details step asked for");
    }

    /// <summary>
    /// The heading names the part, so no cell repeats it — the card the plant reads every shift should not say the
    /// same number twice (owner direction, 2026-12-11).
    /// </summary>
    [TestMethod]
    public void Unit_GenericRequestDeclaredCellsTests_AReturningPickupsPart_IsDrawnByTheHeadingAndNotByACell()
    {
        var request = GenericRequest(
            "pickup-fg",
            new Dictionary<string, string>
            {
                ["Part"] = "12345-01",
                ["Part Type"] = "Stamped Part",
                ["# of Skids"] = "3",
                ["part.number"] = "12345-01",
                ["part.sequence"] = "30",
                ["part.quantityOnHand"] = "146",
                ["part.answeredBy"] = "VisualOwnPart",
            });

        var order = WaitlistSessionOrderFactory.CreateSessionOrder(request, declaration: ReturningPickupDeclaration());

        StringAssert.Contains(order.Subtitle, "12345", "the heading names the part this card is about");
        Assert.IsFalse(
            order.Cells.Any(cell => string.Equals(cell.Value, "12345-01", StringComparison.Ordinal)),
            "so no cell says the same number again");
        Assert.IsTrue(
            order.Cells.Any(cell => cell.Label == "Part Type"),
            "the facts the card exists for are still drawn");
        Assert.IsTrue(
            order.Cells.Any(cell => string.Equals(cell.Value, "146", StringComparison.Ordinal)),
            "and the units on hand, which the heading does not carry");
    }

    private static WaitlistRequest GenericRequest(string itemCode, Dictionary<string, string> answers) => new()
    {
        Item = itemCode,
        Category = itemCode.StartsWith("deliver", StringComparison.Ordinal) ? "Deliver" : "Pickup",
        IsGeneric = true,
        Building = "Expo Drive",
        WorkCenter = "WC-1",
        WorkCenterName = "PC-1",
        InputValue = answers.TryGetValue("Part", out var part) ? part : null,
        Answers = answers,
    };

    private static RequestItemConfiguration Declaration(string itemCode) => new()
    {
        Item = itemCode,
        Category = "Deliver",
        IsAvailable = true,
        DetailFields =
        (RequestItemFieldDefinition[])
        [
            Field("Part", RequestItemFieldDefinition.Sources.Job, 1),
            Field("Quantity", RequestItemFieldDefinition.Sources.Job, 2),
            Field("Work center", RequestItemFieldDefinition.Sources.Fixed, 3),
            Field("Destination", RequestItemFieldDefinition.Sources.Fixed, 4),
        ],
    };

    private static RequestItemConfiguration ReturningPickupDeclaration() => new()
    {
        Item = "pickup-fg",
        Category = "Pickup",
        IsAvailable = true,
        DetailFields =
        (RequestItemFieldDefinition[])
        [
            Field("Part", RequestItemFieldDefinition.Sources.Job, 1),
            Field("Part Type", RequestItemFieldDefinition.Sources.Job, 2),
            Field("# of Skids", RequestItemFieldDefinition.Sources.Answer, 3),
        ],
    };

    private static RequestItemFieldDefinition Field(string label, string source, int order) => new()
    {
        Label = label,
        Source = source,
        Order = order,
    };
}
