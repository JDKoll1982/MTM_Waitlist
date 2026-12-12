using Microsoft.VisualStudio.TestTools.UnitTesting;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_Settings;

[TestClass]
public sealed class RequestItemCatalogTests
{
    [TestMethod]
    public void Service_RequestItemCatalogTests_Catalog_HasAllTwentyFourRows()
    {
        Assert.AreEqual(24, RequestItemCatalog.TotalCount);
        Assert.AreEqual(24, RequestItemCatalog.Items.Count);
    }

    [TestMethod]
    public void Service_RequestItemCatalogTests_Catalog_CountsPerCategoryMatchSpec()
    {
        Assert.AreEqual(11, RequestItemCatalog.GetByCategory(RequestCategory.Pickup).Count);
        Assert.AreEqual(9, RequestItemCatalog.GetByCategory(RequestCategory.Deliver).Count);
        Assert.AreEqual(3, RequestItemCatalog.GetByCategory(RequestCategory.Assist).Count);
        Assert.AreEqual(1, RequestItemCatalog.GetByCategory(RequestCategory.Other).Count);
    }

    [TestMethod]
    public void Service_RequestItemCatalogTests_Catalog_PickupStartsWithPickupCoilEndsWithHopper()
    {
        var pickup = RequestItemCatalog.GetByCategory(RequestCategory.Pickup);
        Assert.AreEqual("pickup-coil", pickup[0].Id);
        Assert.AreEqual("pickup-hopper", pickup[^1].Id);
    }

    [TestMethod]
    public void Service_RequestItemCatalogTests_Catalog_IncludesLegacyOnlyRowsAdded20260908()
    {
        // Wrong Coil / Wrong Flatstock (Deliver-correct + Pickup-wrong), scrap offal removal,
        // hopper pickup, and table remove were folded into the canonical catalog on 2026-09-08.
        Assert.IsNotNull(RequestItemCatalog.FindById("deliver-wrong-coil"));
        Assert.IsNotNull(RequestItemCatalog.FindById("deliver-wrong-flatstock"));
        Assert.IsNotNull(RequestItemCatalog.FindById("pickup-scrap"));
        Assert.IsNotNull(RequestItemCatalog.FindById("pickup-hopper"));
        Assert.IsNotNull(RequestItemCatalog.FindById("assist-table-remove"));
    }

    [TestMethod]
    public void Service_RequestItemCatalogTests_Catalog_DeliverComponentMirrorsThePickupComponentChoice()
    {
        // Added 2026-09-22: a job carrying a component is offered a Deliver component wherever Pickup offers
        // one, so the two families cannot drift apart again.
        var deliver = RequestItemCatalog.FindById("deliver-component");
        var pickup = RequestItemCatalog.FindById("pickup-component")!;

        Assert.IsNotNull(deliver);
        Assert.AreEqual(RequestCategory.Deliver, deliver!.Category);
        Assert.AreEqual(pickup.NormalizedName, deliver.NormalizedName);
        Assert.AreEqual(pickup.CardLine2Template, deliver.CardLine2Template);
        Assert.AreEqual("deliver-component", deliver.ProducedValue);
        Assert.AreEqual("Deliver", deliver.UmbrellaVerb);
    }

    [TestMethod]
    public void Service_RequestItemCatalogTests_Catalog_UmbrellaVerbMapsToCategory()
    {
        // The die Items are the exception the catalog declares for themselves: their first line names the thing
        // being moved rather than the bare Category word (FR-053).
        Assert.AreEqual("Pickup", RequestItemCatalog.FindById("pickup-coil")!.UmbrellaVerb);
        Assert.AreEqual("Deliver", RequestItemCatalog.FindById("deliver-coil")!.UmbrellaVerb);
        Assert.AreEqual("Assist", RequestItemCatalog.FindById("assist-coil-turn")!.UmbrellaVerb);
        Assert.AreEqual("Other", RequestItemCatalog.FindById("other")!.UmbrellaVerb);
    }

    [TestMethod]
    public void Service_RequestItemCatalogTests_Catalog_FindByIdIsCaseInsensitive()
    {
        Assert.IsNotNull(RequestItemCatalog.FindById("PICKUP-COIL"));
        Assert.IsNotNull(RequestItemCatalog.FindById("Other"));
        Assert.IsNull(RequestItemCatalog.FindById("does-not-exist"));
    }

    [TestMethod]
    public void Service_RequestItemCatalogTests_Catalog_UmbrellaVerbOverridesTheWrongMaterialItems()
    {
        // The two wrong-material Items carry their own first line, pinned verbatim, rather than the
        // plain Category word (contract §2, FR-029); the die and scrap Items do the same (FR-053).
        Assert.AreEqual("Wrong Coil Bring:", RequestItemCatalog.FindById("deliver-wrong-coil")!.UmbrellaVerb);
        Assert.AreEqual("Wrong Flatstock Bring:", RequestItemCatalog.FindById("deliver-wrong-flatstock")!.UmbrellaVerb);
        Assert.AreEqual("Pickup Die:", RequestItemCatalog.FindById("pickup-die")!.UmbrellaVerb);
        Assert.AreEqual("Deliver Die:", RequestItemCatalog.FindById("deliver-die")!.UmbrellaVerb);
        Assert.AreEqual(
            "Pickup Scrap:",
            RequestItemCatalog.FindById("pickup-scrap")!.UmbrellaVerb,
            "A scrap card names the kind of request, so the type its identifier fills reads as the thing picked up.");
        Assert.AreEqual("Deliver", RequestItemCatalog.FindById("deliver-coil")!.UmbrellaVerb);
    }

    [TestMethod]
    public void Service_RequestItemCatalogTests_Catalog_EveryItemDeclaresADisplayNameResourceKeyAndALine2Template()
    {
        foreach (var item in RequestItemCatalog.Items)
        {
            Assert.AreEqual(
                RequestItemCatalog.DisplayNameResourceKeyFor(item.Id),
                item.DisplayNameResourceKey,
                $"Item '{item.Id}' must carry its display-name resource key.");
            Assert.IsFalse(
                string.IsNullOrWhiteSpace(item.CardLine2Template),
                $"Item '{item.Id}' must carry a Line 2 template.");
        }
    }

    /// <summary>
    /// Every Item's display name is shipped, so a card's heading names the item in the plant's own words rather than
    /// falling back to the catalogue's normalized spelling (owner direction, 2026-12-11).
    /// </summary>
    [TestMethod]
    public void Service_RequestItemCatalogTests_Catalog_EveryItemsDisplayNameIsShipped()
    {
        var resources = File.ReadAllText(Path.Combine(
            RepositoryPatternScan.FindRepositoryRoot(),
            "Strings",
            "en-us",
            "Resources.resw"));

        foreach (var item in RequestItemCatalog.Items)
        {
            StringAssert.Contains(
                resources,
                $"name=\"{RequestItemCatalog.DisplayNameResourceKeyFor(item.Id)}\"",
                $"Item '{item.Id}' has no display-name entry, so its card heading would read its catalogue code spelling.");
        }
    }

    [TestMethod]
    public void Service_RequestItemCatalogTests_Catalog_TheThreeProductPickupsShareOneItemStepLabel()
    {        // Superseded 2026-09-14 (FR-053). The identifier used to be the language's one conditional — the die's
        // The job, not the person, decides whether its product is FG, WIP or outside service, so the Item step
        // asks the question once and the card states the answer (FR-091).
        foreach (var itemId in new[] { "pickup-fg", "pickup-wip", "pickup-outside-service" })
        {
            var item = RequestItemCatalog.FindById(itemId)!;

            Assert.IsTrue(RequestItemCatalog.SharesProductPickupLabel(itemId), $"{itemId} shares the product label.");
            Assert.AreEqual("Finished Product", RequestItemCatalog.ResolveItemStepLabel(item), $"{itemId}'s Item-step label.");
        }

        // Every other Item keeps its own name on that step.
        foreach (var item in RequestItemCatalog.Items.Where(item => !RequestItemCatalog.SharesProductPickupLabel(item.Id)))
        {
            Assert.AreEqual(
                RequestItemCatalog.ResolveDisplayName(item),
                RequestItemCatalog.ResolveItemStepLabel(item),
                $"Item '{item.Id}' must keep its own name on the Item step.");
        }
    }

    [TestMethod]
    public void Service_RequestItemCatalogTests_Catalog_DieItemsDeclareTheirOwnTwoLines()
    {        // Superseded 2026-09-14 (FR-053). The identifier used to be the language's one conditional — the die's
        // location at Home Location, otherwise its number. Both lines now carry what the handler needs in one
        // read: which job part the die is for, then the die's own number and where the die is. Nothing in the
        // shipped catalog uses the conditional syntax any more; the resolver still supports it.
        foreach (var itemId in new[] { "pickup-die", "deliver-die" })
        {
            var die = RequestItemCatalog.FindById(itemId)!;

            Assert.AreEqual("{die}", die.CardLine2Template, $"{itemId}'s identifier is the die and its location, composed as one value.");
            Assert.AreEqual(
                "{umbrella} {die_with_part}",
                die.CardLine1Template,
                $"{itemId}'s first line names the part the die is for and the die itself, in that order.");
        }
    }
}
