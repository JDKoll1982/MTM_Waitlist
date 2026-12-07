using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.ViewModels;
using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The item step offers one card per question a request can ask, not one card per stored item code: six on Pickup, five
/// on Deliver, one on Other, with no category showing the same card twice.
/// </summary>
[TestClass]
public sealed class GenericRequestItemShapeTests
{
    private static (GenericRequestItemViewModel ViewModel, StubGenericRequestNavigator Navigator) Create(
        RequestCategory category)
    {
        // The read still answers with the catalogue's rows, which is what the step used to draw one card each from.
        // The cards it now draws must come from the shape list instead, so the count proves the collapse.
        var catalogue = RequestItemCatalog.GetByCategory(category)
            .Select(definition => new GenericRequestItemOption(
                Code: definition.Id,
                Name: RequestItemCatalog.ResolveDisplayName(definition),
                NeedsPart: false,
                NeedsDunnage: false,
                NeedsScrap: false,
                NeedsDie: false,
                PromptText: string.Empty,
                AnswerKind: GenericRequestAnswerKind.None,
                AnswerOptions: Array.Empty<string>(),
                MinLength: 0,
                MaxLength: 0,
                AllottedMinutes: null))
            .ToArray();

        var data = new StubGenericRequestStepData
        {
            Items = GenericRequestStepResult<GenericRequestItemOption>.Populated(catalogue, DateTimeOffset.UtcNow),
        };
        var navigator = new StubGenericRequestNavigator();
        navigator.Draft.Category = category.ToString();

        return (new GenericRequestItemViewModel(data, navigator), navigator);
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemShapeTests_PickupOffersOneCardPerShape()
    {
        var (viewModel, _) = Create(RequestCategory.Pickup);

        await viewModel.LoadAsync();

        CollectionAssert.AreEqual(
            new[] { "Part", "Die", "Dunnage", "Scrap", "Thing at this work centre", "Other" },
            viewModel.Options.Select(option => option.Name).ToArray(),
            "Pickup must offer the six shapes, in order");
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemShapeTests_DeliverOffersNoScrapCardAndOtherOffersOnlyOther()
    {
        var (deliver, _) = Create(RequestCategory.Deliver);
        var (other, _) = Create(RequestCategory.Other);

        await deliver.LoadAsync();
        await other.LoadAsync();

        CollectionAssert.AreEqual(
            new[] { "Part", "Die", "Dunnage", "Thing at this work centre", "Other" },
            deliver.Options.Select(option => option.Name).ToArray(),
            "Deliver has no scrap item, so it must not offer a scrap card");

        CollectionAssert.AreEqual(
            new[] { "Other" },
            other.Options.Select(option => option.Name).ToArray(),
            "a category with one outcome must offer one card");
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemShapeTests_NoCategoryShowsTheSameCardTitleTwice()
    {
        foreach (var category in Enum.GetValues<RequestCategory>())
        {
            var (viewModel, _) = Create(category);

            await viewModel.LoadAsync();

            var titles = viewModel.Options.Select(option => option.Name).ToArray();

            Assert.AreEqual(
                titles.Length,
                titles.Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                $"{category} must not show two cards with the same title");
        }
    }

    /// <summary>
    /// The store's vocabulary is untouched: every catalogue item a request can be raised as is still produced by a
    /// shape on its own category, so no request the plant can raise today becomes impossible.
    /// </summary>
    [TestMethod]
    public void Unit_GenericRequestItemShapeTests_EveryRequestableCatalogueCodeIsStillProducedByAShape()
    {
        foreach (var category in Enum.GetValues<RequestCategory>())
        {
            var produced = GenericRequestItemShapes.ProducedCodes(category.ToString());

            foreach (var definition in RequestItemCatalog.GetByCategory(category))
            {
                if (definition.Id.StartsWith("assist-", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.IsFalse(
                        produced.Contains(definition.Id, StringComparer.OrdinalIgnoreCase),
                        "an Assist item is never offered by a shape, so it must not be produced by one either");
                    continue;
                }

                Assert.IsTrue(
                    produced.Contains(definition.Id, StringComparer.OrdinalIgnoreCase),
                    $"{definition.Id} must still be reachable on {category}");
            }
        }
    }

    /// <summary>A code belongs to exactly one shape on its category, so a draft always has one card to reopen on.</summary>
    [TestMethod]
    public void Unit_GenericRequestItemShapeTests_EveryCodeIsProducedByExactlyOneShape()
    {
        foreach (var category in Enum.GetValues<RequestCategory>())
        {
            var codes = GenericRequestItemShapes.For(category.ToString())
                .SelectMany(definition => definition.Produces)
                .ToArray();

            Assert.AreEqual(
                codes.Length,
                codes.Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                $"{category} must not produce one stored code from two shapes");
        }
    }

    /// <summary>
    /// A draft raised before the collapse still opens on the card that owns it, and keeping that card does not lose the
    /// item the request was raised as.
    /// </summary>
    [TestMethod]
    [DataRow("pickup-fg", "Thing at this work centre", DisplayName = "a product pickup reopens on the thing card")]
    [DataRow("pickup-coil", "Part", DisplayName = "a material pickup reopens on the part card")]
    [DataRow("pickup-die", "Die", DisplayName = "a die pickup reopens on the die card")]
    [DataRow("pickup-scrap", "Scrap", DisplayName = "a scrap pickup reopens on the scrap card")]
    [DataRow("other", "Other", DisplayName = "a description reopens on the other card")]
    public async Task Unit_GenericRequestItemShapeTests_AnOlderDraftReopensOnTheCardThatOwnsItsItem(
        string itemCode,
        string expectedCard)
    {
        var (viewModel, navigator) = Create(RequestCategory.Pickup);
        navigator.Draft.ItemCode = itemCode;
        navigator.Draft.ItemName = "recorded name";
        navigator.Draft.Answer = itemCode == "other" ? "the standing desk by the window" : string.Empty;

        await viewModel.LoadAsync();

        Assert.IsNotNull(viewModel.Selected, $"{itemCode} must find its card again");
        Assert.AreEqual(expectedCard, viewModel.Selected.Name);

        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(itemCode, navigator.Draft.ItemCode, "keeping the card must not lose the stored item");
    }

    /// <summary>
    /// The thing card asks which thing, and only a finished product goes on to be named: a riser table or a hopper is
    /// the whole request, so nothing else is asked of it but how many (FR-007, FR-008).
    /// </summary>
    [TestMethod]
    [DataRow("Riser table", "pickup-riser-table", false, DisplayName = "a riser table is named by the card")]
    [DataRow("Hopper", "pickup-hopper", false, DisplayName = "a hopper is named by the card")]
    [DataRow("Finished product", "", true, DisplayName = "a finished product is named by the part step")]
    public async Task Unit_GenericRequestItemShapeTests_TheThingCardAsksWhichThing(
        string answer,
        string expectedItemCode,
        bool expectsPartStep)
    {
        var (viewModel, navigator) = Create(RequestCategory.Pickup);
        await viewModel.LoadAsync();
        var thing = viewModel.Options.Single(option => option.Name == "Thing at this work centre");

        viewModel.Selected = thing;

        CollectionAssert.AreEqual(
            new[] { "Riser table", "Hopper", "Finished product" },
            thing.AnswerOptions.ToArray(),
            "Pickup offers both fixed things and its own product");

        viewModel.Answer = answer;
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(expectedItemCode, navigator.Draft.ItemCode, "a fixed thing names its own item");
        Assert.AreEqual(expectsPartStep, navigator.Draft.RequiresPart, "only a product is named by the part step");
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemShapeTests_TheThingCardOnDeliverOffersNoProduct()
    {
        var (viewModel, _) = Create(RequestCategory.Deliver);
        await viewModel.LoadAsync();

        var thing = viewModel.Options.Single(option => option.Name == "Thing at this work centre");

        CollectionAssert.AreEqual(
            new[] { "Riser table", "Hopper" },
            thing.AnswerOptions.ToArray(),
            "Deliver has no product item, so it must not offer one");
    }

    /// <summary>
    /// A shape whose page names the item behind it records the code itself, so a die or a dunnage request still
    /// submits the item it always did.
    /// </summary>
    [TestMethod]
    [DataRow("Pickup", "Die", "pickup-die", DisplayName = "a Pickup die")]
    [DataRow("Deliver", "Die", "deliver-die", DisplayName = "a Deliver die")]
    [DataRow("Pickup", "Dunnage", "pickup-dunnage", DisplayName = "Pickup dunnage")]
    [DataRow("Deliver", "Dunnage", "deliver-dunnage", DisplayName = "Deliver dunnage")]
    [DataRow("Pickup", "Scrap", "pickup-scrap", DisplayName = "Pickup scrap")]
    public async Task Unit_GenericRequestItemShapeTests_ACardWhosePageNamesTheItemRecordsItsCode(
        string category,
        string cardTitle,
        string expectedItemCode)
    {
        var (viewModel, navigator) = Create(Enum.Parse<RequestCategory>(category));
        await viewModel.LoadAsync();

        viewModel.Selected = viewModel.Options.Single(option => option.Name == cardTitle);
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(expectedItemCode, navigator.Draft.ItemCode, $"{cardTitle} on {category} names its own item");
    }

    /// <summary>
    /// A product request reopened from a draft comes back with its thing already answered, because the product's code is
    /// derived rather than carried on the card.
    /// </summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemShapeTests_AProductRequestReopensWithItsAnswer()
    {
        var (viewModel, navigator) = Create(RequestCategory.Pickup);
        navigator.Draft.ItemCode = "pickup-wip";
        navigator.Draft.RequiresPart = true;

        await viewModel.LoadAsync();

        Assert.AreEqual("Thing at this work centre", viewModel.Selected?.Name);
        Assert.AreEqual("Finished product", viewModel.Answer, "the thing the draft names is the answer that reopens");
    }

    /// <summary>
    /// A category's codes are only its own, so the list a test compares against the catalogue cannot hide a code that no
    /// category can record.
    /// </summary>
    [TestMethod]
    public void Unit_GenericRequestItemShapeTests_ACategoryProducesOnlyItsOwnCodes()
    {
        foreach (var category in new[] { RequestCategory.Pickup, RequestCategory.Deliver })
        {
            var foreign = category == RequestCategory.Pickup ? "deliver-" : "pickup-";

            Assert.IsFalse(
                GenericRequestItemShapes.ProducedCodes(category.ToString())
                    .Any(code => code.StartsWith(foreign, StringComparison.OrdinalIgnoreCase)),
                $"{category} must not claim another category's item codes");
        }
    }
}
