using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.Services;
using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The flow visits the conditional steps only when the chosen item needs them, and never leaves the flow
/// (015-generic-wc-ui-shell, FR-004).
/// </summary>
[TestClass]
public sealed class GenericRequestFlowRulesTests
{
    [TestMethod]
    public void Audit_GenericRequestFlowRulesTests_APlainRequestSkipsEveryConditionalStep()
    {
        var order = GenericRequestFlowRules.Order(new GenericRequestDraft());

        CollectionAssert.AreEqual(
            new[]
            {
                GenericRequestStep.WorkCenter,
                GenericRequestStep.Category,
                GenericRequestStep.Item,
                GenericRequestStep.Details,
                GenericRequestStep.Summary,
                GenericRequestStep.Result,
            },
            order.ToArray(),
            "a request that states a configured answer and needs nothing extra should visit six steps");
    }

    [TestMethod]
    public void Audit_GenericRequestFlowRulesTests_ARequestThatNeedsAProvedPartVisitsThePartStep()
    {
        var draft = new GenericRequestDraft { RequiresPart = true };

        var order = GenericRequestFlowRules.Order(draft);

        Assert.AreEqual(
            GenericRequestStep.Part,
            GenericRequestFlowRules.NextStep(draft, GenericRequestStep.Item),
            "an item that asks for a proved part should reach the part step after the item step");

        Assert.AreEqual(
            GenericRequestStep.Details,
            GenericRequestFlowRules.NextStep(draft, GenericRequestStep.Part),
            "the part step should lead on to the details step");
    }

    [TestMethod]
    public void Audit_GenericRequestFlowRulesTests_ARequestThatNeedsADieNeverShowsDunnage()
    {
        var draft = new GenericRequestDraft { RequiresDie = true };

        var order = GenericRequestFlowRules.Order(draft);

        CollectionAssert.Contains(order.ToArray(), GenericRequestStep.Die, "the die step is missing");
        CollectionAssert.DoesNotContain(order.ToArray(), GenericRequestStep.Dunnage, "the dunnage step should not be reached");
        CollectionAssert.DoesNotContain(order.ToArray(), GenericRequestStep.Scrap, "the scrap step should not be reached");
        Assert.AreEqual(
            GenericRequestStep.Die,
            GenericRequestFlowRules.NextStep(draft, GenericRequestStep.Item),
            "the item step does not lead to the die step");
    }

    [TestMethod]
    [DataRow(GenericRequestStep.Dunnage, DisplayName = "a dunnage request")]
    [DataRow(GenericRequestStep.Scrap, DisplayName = "a scrap request")]
    [DataRow(GenericRequestStep.Die, DisplayName = "a die request")]
    public void Audit_GenericRequestFlowRulesTests_ARequestAnsweredOnItsOwnStepSkipsTheDetailsPage(GenericRequestStep answerStep)
    {
        var draft = new GenericRequestDraft
        {
            RequiresDunnage = answerStep == GenericRequestStep.Dunnage,
            RequiresScrap = answerStep == GenericRequestStep.Scrap,
            RequiresDie = answerStep == GenericRequestStep.Die,
        };

        var order = GenericRequestFlowRules.Order(draft);

        CollectionAssert.DoesNotContain(
            order.ToArray(),
            GenericRequestStep.Details,
            "these requests answer one thing on their own step, so the details page has nothing to ask them");
        Assert.AreEqual(
            answerStep,
            GenericRequestFlowRules.NextStep(draft, GenericRequestStep.Item),
            "the item step should lead straight to the step that answers it");
        Assert.AreEqual(
            GenericRequestStep.Summary,
            GenericRequestFlowRules.NextStep(draft, answerStep),
            "the answer step should lead on to the confirmation");
        Assert.AreEqual(
            answerStep,
            GenericRequestFlowRules.PreviousStep(draft, GenericRequestStep.Summary),
            "going back from the confirmation should return to the answer step, not to a page that was never shown");
    }

    /// <summary>
    /// The Other category is the description and nothing else: its item is written on the category step, so the flow
    /// asks for no item and no details, and the review follows the category directly (owner direction, 2026-12-11).
    /// </summary>
    [TestMethod]
    public void Audit_GenericRequestFlowRulesTests_AnOtherCategoryAsksForNoItemAndGoesStraightToTheReview()
    {
        var draft = new GenericRequestDraft { Category = "Other", ItemCode = "other" };

        var order = GenericRequestFlowRules.Order(draft);

        CollectionAssert.DoesNotContain(
            order.ToArray(),
            GenericRequestStep.Item,
            "the category already asked the only question the item step could ask");
        CollectionAssert.DoesNotContain(
            order.ToArray(),
            GenericRequestStep.Details,
            "a description is the answer, so the details page would only stand between it and the review");
        Assert.AreEqual(
            GenericRequestStep.Summary,
            GenericRequestFlowRules.NextStep(draft, GenericRequestStep.Category),
            "the category step should lead straight to the review");
        Assert.AreEqual(
            GenericRequestStep.Category,
            GenericRequestFlowRules.PreviousStep(draft, GenericRequestStep.Summary),
            "going back from the review should return to the category step, not to a page that was never shown");
    }

    [TestMethod]
    public void Audit_GenericRequestFlowRulesTests_AProvedPartRequestKeepsTheDetailsPage()
    {
        var draft = new GenericRequestDraft { RequiresPart = true };

        CollectionAssert.Contains(
            GenericRequestFlowRules.Order(draft).ToArray(),
            GenericRequestStep.Details,
            "a proved-part request is not one of the three answered on their own step, so it still answers details");
    }

    [TestMethod]
    [DataRow("MMC0000658", RequestPartType.Coil, DisplayName = "a coil")]
    [DataRow("MMF0005511", RequestPartType.Flatstock, DisplayName = "a flatstock")]
    public void Audit_GenericRequestFlowRulesTests_ACoilOrFlatstockSkipsTheDetailsPage(string partNumber, RequestPartType partType)
    {
        // The kind is the plant's classification of the number, which the part step recorded, so the draft carries it
        // here rather than the page guessing from the number's prefix.
        var draft = new GenericRequestDraft { RequiresPart = true, PartNumber = partNumber, PartType = partType };

        CollectionAssert.DoesNotContain(
            GenericRequestFlowRules.Order(draft).ToArray(),
            GenericRequestStep.Details,
            "a coil and a flatstock are stated by the part step alone, so the details page has nothing to ask");
        Assert.AreEqual(
            GenericRequestStep.Summary,
            GenericRequestFlowRules.NextStep(draft, GenericRequestStep.Part),
            "the part step should lead straight to the review");
        Assert.AreEqual(
            GenericRequestStep.Part,
            GenericRequestFlowRules.PreviousStep(draft, GenericRequestStep.Summary),
            "going back from the review should return to the part step, not to a page that was never shown");
    }

    [TestMethod]
    public void Audit_GenericRequestFlowRulesTests_APartThatIsNotACoilOrFlatstockKeepsTheDetailsPage()
    {
        var draft = new GenericRequestDraft
        {
            RequiresPart = true,
            PartNumber = "100-AAA",
            PartType = RequestPartType.StampedPart,
        };

        CollectionAssert.Contains(
            GenericRequestFlowRules.Order(draft).ToArray(),
            GenericRequestStep.Details,
            "only the coil and flatstock kinds skip the details page; every other part still answers it");
    }

    [TestMethod]
    public void Audit_GenericRequestFlowRulesTests_TheEndsOfTheFlowAreClamped()
    {
        var draft = new GenericRequestDraft();

        Assert.AreEqual(
            GenericRequestStep.Result,
            GenericRequestFlowRules.NextStep(draft, GenericRequestStep.Result),
            "the last step has no successor, so it should stay at the result");

        Assert.AreEqual(
            GenericRequestStep.WorkCenter,
            GenericRequestFlowRules.PreviousStep(draft, GenericRequestStep.WorkCenter),
            "the first step has no predecessor, so it should stay at the work center");

        Assert.AreEqual(
            GenericRequestStep.WorkCenter,
            GenericRequestFlowRules.PreviousStep(draft, GenericRequestStep.Category),
            "the category step should go back to the work center");
    }

    [TestMethod]
    public void Audit_GenericRequestFlowRulesTests_EveryStepInTheOrderIsReachableFromItsPredecessor()
    {
        var draft = new GenericRequestDraft { RequiresPart = true, RequiresDunnage = true, RequiresScrap = true, RequiresDie = true };
        var order = GenericRequestFlowRules.Order(draft);

        for (var index = 0; index < order.Count - 1; index++)
        {
            Assert.AreEqual(
                order[index + 1],
                GenericRequestFlowRules.NextStep(draft, order[index]),
                $"the step {order[index]} does not lead to {order[index + 1]}");

            Assert.AreEqual(
                order[index],
                GenericRequestFlowRules.PreviousStep(draft, order[index + 1]),
                $"the step {order[index + 1]} does not lead back to {order[index]}");
        }
    }
}
