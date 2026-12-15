using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.Services;
using MTM_Waitlist.Module_Waitlist.Models;

namespace MTM_Waitlist.Tests.Module_Waitlist.Models;

/// <summary>
/// The card's two lines, resolved from the Item the request was raised with (T056, FR-005, FR-029). The
/// resolver is Item-keyed and has no legacy type/subtype path, so these checks are also the guard that the
/// retired pair cannot come back as a second way to name a request.
/// </summary>
[TestClass]
public sealed class WaitlistRequestTitlesTests
{
    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine1_NamesTheItemBeforeTheValueItIntroduces()
    {
        // A card whose identifier is a value says what the item is before it, so the heading and the value read as one
        // statement (owner direction, 2026-12-11).
        foreach (var itemId in new[] { "pickup-coil", "deliver-coil", "assist-coil-turn", "pickup-fg", "deliver-wrong-coil" })
        {
            var item = Find(itemId)!;
            var line1 = WaitlistRequestTitles.ResolveLine1(item);

            StringAssert.StartsWith(line1, item.Category.ToString(), $"`{itemId}` names its category first");
            StringAssert.Contains(
                line1,
                RequestItemCatalog.ResolveDisplayName(item),
                $"`{itemId}` names the item itself rather than its category alone");
            StringAssert.EndsWith(line1, ":", $"`{itemId}` introduces the value that follows it");
        }

        // An item whose identifier is its own name already says it, so it keeps the bare category word.
        Assert.AreEqual("Pickup", WaitlistRequestTitles.ResolveLine1(Find("pickup-riser-table")));
        Assert.AreEqual("Deliver", WaitlistRequestTitles.ResolveLine1(Find("deliver-hopper")));

        // The Other category's item is called Other too, so the name is said once.
        Assert.AreEqual("Other:", WaitlistRequestTitles.ResolveLine1(Find("other")));
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine1_AGenericRequestNamesTheItemBeforeItsIdentifier()
    {
        var finishedGoods = new WaitlistRequest
        {
            Category = "Pickup",
            Item = "pickup-fg",
            IsGeneric = true,
            Answers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [GenericRequestPartAnswer.PartNumberKey] = "21-28841-006",
            },
        };

        var finishedGoodsLine = WaitlistRequestTitles.ResolveLine1(
            finishedGoods.ItemDefinition,
            WaitlistRequestTitles.ResolveContext(finishedGoods));

        StringAssert.StartsWith(
            finishedGoodsLine,
            "Pickup ",
            "a generic card names its category first, because no job is behind the request");
        StringAssert.Contains(
            finishedGoodsLine,
            RequestItemCatalog.ResolveDisplayName(finishedGoods.ItemDefinition!),
            "and then the item itself, so the part number that follows is introduced");
        StringAssert.EndsWith(finishedGoodsLine, ":", "before the value the card's identifier supplies");

        var component = new WaitlistRequest { Category = "Deliver", Item = "deliver-component", IsGeneric = true };

        var componentLine = WaitlistRequestTitles.ResolveLine1(
            component.ItemDefinition,
            WaitlistRequestTitles.ResolveContext(component));

        StringAssert.StartsWith(componentLine, "Deliver ", "a deliver card does the same");
        StringAssert.Contains(componentLine, RequestItemCatalog.ResolveDisplayName(component.ItemDefinition!));
        StringAssert.EndsWith(componentLine, ":");

        var other = new WaitlistRequest { Category = "Other", Item = "other", IsGeneric = true };

        Assert.AreEqual(
            "Other:",
            WaitlistRequestTitles.ResolveLine1(other.ItemDefinition, WaitlistRequestTitles.ResolveContext(other)),
            "the Other category's item is called Other too, so the name is said once");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_AGenericRequestNamesThePartItRecordedOnItself()
    {
        // The symptom this pins: a generic part request records the proved part on its answers, not on a job, so its
        // card named no part at all (owner report, 2026-12-11).
        var request = new WaitlistRequest
        {
            Category = "Deliver",
            Item = "deliver-component",
            IsGeneric = true,
            Answers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [GenericRequestPartAnswer.PartNumberKey] = "21-28841-006",
            },
        };

        var line = WaitlistRequestTitles.ResolveLine2(
            request.ItemDefinition,
            WaitlistRequestTitles.ResolveContext(request));

        Assert.AreEqual("21-28841-006", line.Text, "the card names the part the request proved");
        Assert.IsTrue(line.IsResolved, "and reads as a resolved identifier, not as a configuration fault");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine1_NoLongerUsesTheRetiredWrongMaterialPhrase()
    {
        // The wrong-material Items carry no first-line template, so their heading is the category and the item
        // followed by the material that should have been there. The retired pinned phrase would put the reason before
        // the material, which the heading now introduces itself.
        foreach (var itemId in new[] { "deliver-wrong-coil", "deliver-wrong-flatstock" })
        {
            var line1 = WaitlistRequestTitles.ResolveLine1(Find(itemId));

            Assert.AreNotEqual("Wrong Coil Bring:", line1);
            Assert.AreNotEqual("Wrong Flatstock Bring:", line1);
            StringAssert.StartsWith(line1, "Deliver ");
            StringAssert.EndsWith(line1, ":");
        }
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine1_IsEmptyWhenTheStoredCodeIsNotCatalogued()
    {
        // No legacy fallback: an Item the catalog does not describe gets no invented phrase.
        Assert.AreEqual(string.Empty, WaitlistRequestTitles.ResolveLine1(null));
        Assert.AreEqual(string.Empty, WaitlistRequestTitles.ResolveLine1(RequestItemCatalog.FindById("no-such-item")));
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_ResolvesAFixedIdentifier()
    {
        var riserTable = WaitlistRequestTitles.ResolveLine2(Find("pickup-riser-table"), new RequestItemLine2Context());
        Assert.IsTrue(riserTable.IsResolved);
        Assert.AreEqual("Riser Table", riserTable.Text);

        Assert.AreEqual("Hopper", WaitlistRequestTitles.ResolveLine2(Find("pickup-hopper"), new RequestItemLine2Context()).Text);
        Assert.AreEqual("Hopper", WaitlistRequestTitles.ResolveLine2(Find("deliver-hopper"), new RequestItemLine2Context()).Text);
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_ResolvesTheCapturedAnswerForTheFreeTextItem()
    {
        var result = WaitlistRequestTitles.ResolveLine2(
            Find("other"),
            new RequestItemLine2Context(Answer: "Skid 4471 is on the wrong dock"));

        Assert.IsTrue(result.IsResolved);
        Assert.AreEqual("Skid 4471 is on the wrong dock", result.Text);
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_PickupDieShowsTheDieTheRequestIsFor()
    {
        // Superseded 2026-09-20 (FR-054, D22). The identifier used to switch between the die's location and its
        // number depending on the captured destination, and the destination question is retired. What shapes the
        // card now is which die the request is for, so a job carrying two dies is two different cards. The name is
        // the die's number alone — where the die lives is a row the request page lists for itself (FR-057).
        var request = new WaitlistRequest { Category = "Pickup", Item = "pickup-die", InputValue = "D-9001" };

        var result = WaitlistRequestTitles.ResolveLine2(
            Find("pickup-die"),
            WaitlistRequestTitles.ResolveContext(request, TwoDieJob()));

        Assert.IsTrue(result.IsResolved);
        Assert.AreEqual(
            "D-9001",
            result.Text,
            "The card names the die the request is for, not the first die the job happens to carry (FR-057).");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_DieRequestStoredUnderAnyEarlierSpellingStillNamesItsOwnDie()
    {
        // The identifier has been composed three ways: `D-9001-PRESS BAY` (original), `D-9001 - (PRESS BAY)`
        // (2026-09-20, briefly) and `D-9001`, the number alone (2026-09-20, current). A request raised under any of
        // them still carries that spelling in its one value column, and it must keep naming *its own* die: falling
        // back to the job's primary die would put the wrong die on a card a handler acts on, which is the failure the
        // stored value exists to prevent (FR-054, FR-057).
        foreach (var stored in new[] { "D-9001", "D-9001 - (PRESS BAY)", "D-9001-PRESS BAY" })
        {
            var request = new WaitlistRequest { Category = "Pickup", Item = "pickup-die", InputValue = stored };

            var context = WaitlistRequestTitles.ResolveContext(request, TwoDieJob());

            Assert.AreEqual(
                "D-9001",
                context.DieNumber,
                $"'{stored}' must resolve to its own die rather than the job's first, and the number is read apart from "
                + "the stored label instead of being split at a hyphen the number itself may hold.");
            Assert.AreEqual("PRESS BAY", context.DieLocation, $"'{stored}' still yields the die's location for the page.");
            Assert.AreEqual(
                "D-9001",
                WaitlistRequestTitles.ResolveLine2(Find("pickup-die"), context).Text,
                $"'{stored}' renders in the spelling the app composes today.");
        }
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_DieRequestWithNoStoredDieFallsBackToTheJobsOwnDie()
    {
        // A request raised before the picker learned to record its die still has to render, so the job's primary
        // die stands in rather than leaving the card blank or inventing an identifier (FR-005, FR-026).
        var request = new WaitlistRequest { Category = "Pickup", Item = "pickup-die" };

        var result = WaitlistRequestTitles.ResolveLine2(
            Find("pickup-die"),
            WaitlistRequestTitles.ResolveContext(request, DieJob()));

        Assert.IsTrue(result.IsResolved);
        Assert.AreEqual("FGT0002000", result.Text);
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_DieItemsShowTheDieNumber()
    {
        foreach (var itemId in new[] { "pickup-die", "deliver-die" })
        {
            var request = new WaitlistRequest { Category = "Pickup", Item = itemId };

            var result = WaitlistRequestTitles.ResolveLine2(
                Find(itemId),
                WaitlistRequestTitles.ResolveContext(request, DieJob()));

            Assert.IsTrue(result.IsResolved, $"{itemId} resolves its identifier from the job (FR-053).");
            Assert.AreEqual(
                "FGT0002000",
                result.Text,
                $"{itemId}'s identifier is the die's own number, and only its number.");
        }
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine1_DieItemsWriteTheJobsPartThenTheDieInBrackets()
    {
        // Both halves in one read: a handler must learn which part the die makes and which die to fetch without
        // opening anything, so the part leads and the die follows in brackets (owner decision, 2026-11-23).
        foreach (var (itemId, expected) in new[]
        {
            ("pickup-die", "Pickup Die: PART-9003 - (FGT0002000)"),
            ("deliver-die", "Deliver Die: PART-9003 - (FGT0002000)"),
        })
        {
            var request = new WaitlistRequest { Category = "Pickup", Item = itemId };

            var line1 = WaitlistRequestTitles.ResolveLine1(
                Find(itemId),
                WaitlistRequestTitles.ResolveContext(request, DieJob()));

            Assert.AreEqual(expected, line1, $"{itemId}'s first line names the part the die is assigned to and the die.");
        }
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine1_AGenericDieItemNamesThePartTheDieWasSearchedThrough()
    {
        // A generic work center has no job, so the part reaches the card from the answer the request recorded when
        // the requester searched the die through that part (020 FR-012).
        var request = new WaitlistRequest
        {
            Category = "Pickup",
            Item = "pickup-die",
            IsGeneric = true,
            InputValue = "FGT0150-01",
            Answers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [GenericRequestDieAnswer.DieNumberKey] = "FGT0150-01",
                [GenericRequestDieAnswer.DieLocationKey] = "DIE SHOP",
                [GenericRequestDieAnswer.DiePartNumberKey] = "24733467-PKG",
            },
        };

        Assert.AreEqual(
            "Pickup Die: 24733467-PKG - (FGT0150-01)",
            WaitlistRequestTitles.ResolveLine1(request.ItemDefinition, WaitlistRequestTitles.ResolveContext(request)));
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine1_AGenericDieSearchedByItsNumberKeepsItsNumberAlone()
    {
        // Nothing named a part, so the card says the die rather than an empty bracket in front of it.
        var request = new WaitlistRequest
        {
            Category = "Deliver",
            Item = "deliver-die",
            IsGeneric = true,
            InputValue = "FGT0150-01",
            Answers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [GenericRequestDieAnswer.DieNumberKey] = "FGT0150-01",
            },
        };

        Assert.AreEqual(
            "Deliver Die: FGT0150-01",
            WaitlistRequestTitles.ResolveLine1(request.ItemDefinition, WaitlistRequestTitles.ResolveContext(request)));
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine1_DieItemWithNoJobStillSaysWhatKindOfRequestItIs()
    {
        var request = new WaitlistRequest { Category = "Deliver", Item = "deliver-die" };

        var line1 = WaitlistRequestTitles.ResolveLine1(
            request.ItemDefinition,
            WaitlistRequestTitles.ResolveContext(request));

        Assert.AreEqual(
            "Deliver Die:",
            line1,
            "An unresolvable job value degrades to the phrase — never a blank, never a bare template (FR-005).");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveContext_HandsJobValuesOnlyToTheItemsWhoseTemplatesNameThem()
    {
        // The die and job values are job data, and they are handed over only where a template asks for them — so
        // an Item that names none of them keeps the card it had (FR-053).
        var coil = WaitlistRequestTitles.ResolveContext(
            new WaitlistRequest { Category = "Pickup", Item = "pickup-coil" },
            DieJob());

        Assert.IsNull(coil.DieNumber, "pickup-coil's identifier is the coil's number, not the job's die.");
        Assert.IsNull(coil.DieLocation);
        Assert.IsNull(coil.JobPartNumber, "pickup-coil does not name the job's part number, so it is handed none.");
        Assert.IsNull(
            coil.PartNumber,
            "This job holds no coil and no flatstock, so the merged Pickup Item is handed no part rather than a name.");
    }

    /// <summary>A job holding a coil, a flatstock and a component, with a real scrap decision.</summary>
    private static RequestJobPartAvailability MaterialJob() => RequestJobPartAvailability.None with
    {
        HasActiveJob = true,
        HasCoil = true,
        HasFlatstock = true,
        HasComponent = true,
        HasScrapDecision = true,
        JobPartNumber = "PART-9004",
        CoilPartNumber = "MMC0001000",
        FlatstockPartNumber = "MMF0001154",
        ScrapType = "Steel",
    };

    /// <summary>A job holding a component, which is all the component Items need.</summary>
    private static RequestJobPartAvailability ComponentJob() => RequestJobPartAvailability.None with
    {
        HasActiveJob = true,
        HasComponent = true,
        JobPartNumber = "PART-9004",
    };

    /// <summary>
    /// A job whose dunnage parts carry pictures, one of which has none: the operator's answer is matched to the
    /// job's own list, so the two cases can be told apart.
    /// </summary>
    private static RequestJobPartAvailability DunnageJob() => (RequestJobPartAvailability.None with
    {
        HasActiveJob = true,
        HasDunnage = true,
        JobPartNumber = "PART-9004",
    }).WithDunnageParts(
    (MTM_Waitlist.Module_Settings.Models.RequestDunnagePart[])[
        new RequestDunnagePart { PartNumber = "DN-STL-4", WaitlistItem = true, WaitlistName = "Steel Rack", ImagePath = @"X:\Dunnage\Parts\Steel Rack.png" },
        new RequestDunnagePart { PartNumber = "DN-BOX-2", WaitlistItem = true, WaitlistName = "Box Tote" },
    ]);

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveDunnagePartPicturePath_AnswersTheChosenPartsPictureForBothDunnageItems()
    {
        // The dunnage Items name `{dunnage_part}` and not `{part_number}`, so the material-part rule answers
        // nothing for them and the card drew the placeholder even when the chosen part had a picture. The picture
        // has to follow the part the second line names (FR-019).
        foreach (var itemId in new[] { "pickup-dunnage", "deliver-dunnage" })
        {
            var request = new WaitlistRequest { Item = itemId, InputValue = "DN-STL-4" };

            var picture = WaitlistRequestTitles.ResolveDunnagePartPicturePath(
                WaitlistRequestTitles.ResolveContext(request, DunnageJob()),
                DunnageJob());

            Assert.AreEqual(
                @"X:\Dunnage\Parts\Steel Rack.png",
                picture,
                $"'{itemId}' draws the picture of the part its identifier names.");
        }
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveDunnagePartPicturePath_AChoosablePartWithNoPictureAnswersNothing()
    {
        // A part the job carries but nobody pictured is not a picture: the card draws the one shared placeholder
        // rather than a blank or something chosen on the part's behalf (FR-014, FR-020).
        var request = new WaitlistRequest { Item = "deliver-dunnage", InputValue = "DN-BOX-2" };

        Assert.IsNull(
            WaitlistRequestTitles.ResolveDunnagePartPicturePath(
                WaitlistRequestTitles.ResolveContext(request, DunnageJob()),
                DunnageJob()),
            "A part with no picture leaves the card on the shared placeholder.");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveDunnagePartPicturePath_AnAnswerTheJobDoesNotCarryAnswersNothing()
    {
        var request = new WaitlistRequest { Item = "deliver-dunnage", InputValue = "DN-UNKNOWN-9" };

        Assert.IsNull(
            WaitlistRequestTitles.ResolveDunnagePartPicturePath(
                WaitlistRequestTitles.ResolveContext(request, DunnageJob()),
                DunnageJob()),
            "A part the job does not carry has no picture here, so nothing is guessed.");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveDunnagePartPicturePath_AnItemThatAsksForNoDunnageAnswersNothing()
    {
        // The rule is asked for every request, so an Item whose templates name no dunnage part must not pick up
        // the picture of a part some other Item chose.
        var request = new WaitlistRequest { Item = "pickup-coil", InputValue = "DN-STL-4" };

        Assert.IsNull(
            WaitlistRequestTitles.ResolveDunnagePartPicturePath(
                WaitlistRequestTitles.ResolveContext(request, DunnageJob()),
                DunnageJob()),
            "A coil request is not about a dunnage part, whatever its answer happens to spell.");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveDunnagePartPicturePath_ARequestWithNoJobAnswersItsOwnRecordedPicture()
    {
        // A generic dunnage request has no job, so the only place its part's picture can come from is the request
        // itself. Without this the card drew the shared placeholder even though the part had a picture (FR-008).
        var request = new WaitlistRequest
        {
            Item = "deliver-dunnage",
            InputValue = "DN-STL-4",
            Answers = RecordedDunnage("DN-STL-4", @"X:\Dunnage\Parts\Steel Rack.png"),
        };

        Assert.AreEqual(
            @"X:\Dunnage\Parts\Steel Rack.png",
            WaitlistRequestTitles.ResolveDunnagePartPicturePath(
                WaitlistRequestTitles.ResolveContext(request),
                jobAvailability: null,
                request.Answers),
            "A generic dunnage request draws the picture it recorded for itself.");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveDunnagePartPicturePath_AJobSnapshotStillWinsOverTheRecordedPicture()
    {
        var request = new WaitlistRequest
        {
            Item = "deliver-dunnage",
            InputValue = "DN-STL-4",
            Answers = RecordedDunnage("DN-STL-4", @"X:\Elsewhere\other.png"),
        };

        Assert.AreEqual(
            @"X:\Dunnage\Parts\Steel Rack.png",
            WaitlistRequestTitles.ResolveDunnagePartPicturePath(
                WaitlistRequestTitles.ResolveContext(request, DunnageJob()),
                DunnageJob(),
                request.Answers),
            "The job's own picture is still preferred where there is a job.");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveDunnagePartPicturePath_ARequestThatRecordsNoPictureAnswersNothing()
    {
        var request = new WaitlistRequest
        {
            Item = "deliver-dunnage",
            InputValue = "DN-BOX-2",
            Answers = RecordedDunnage("DN-BOX-2", picturePath: string.Empty),
        };

        Assert.IsNull(
            WaitlistRequestTitles.ResolveDunnagePartPicturePath(
                WaitlistRequestTitles.ResolveContext(request),
                jobAvailability: null,
                request.Answers),
            "A part nobody pictured leaves the card on the shared placeholder rather than implying a picture.");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveDunnageGoneMarker_IsShownOnlyForAPartTheCatalogueNoLongerOffers()
    {
        Assert.IsNotNull(
            WaitlistRequestTitles.ResolveDunnageGoneMarker(RecordedDunnage("DN-GONE", offered: false)),
            "A part that has left the catalogue is marked on the request (FR-009).");

        Assert.IsNull(
            WaitlistRequestTitles.ResolveDunnageGoneMarker(RecordedDunnage("DN-STL-4", offered: true)),
            "A part the catalogue still offers carries no marker.");

        Assert.IsNull(
            WaitlistRequestTitles.ResolveDunnageGoneMarker(answers: null),
            "A request that states no dunnage says nothing about a catalogue it never used.");
    }

    private static IReadOnlyDictionary<string, string> RecordedDunnage(
        string partNumber,
        string picturePath = @"X:\Dunnage\Parts\Steel Rack.png",
        bool offered = true,
        string waitlistName = "") =>
        new MTM_Waitlist.Module_Core.Models.GenericRequestDunnageAnswer
        {
            PartNumber = partNumber,
            TypeName = "Rack",
            WaitlistName = waitlistName,
            PicturePath = picturePath,
            Offered = offered,
        }.ToAnswers();

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_ComponentRequestsShowThePartTheOperatorChose()
    {
        // The component Items ask which component the operator needs, so the request carries the part they chose
        // and the card reads it back through `{component}` — the rule the dunnage Items already follow. Before
        // this, nothing supplied the token, so both cards fell back to the Item's own name and the second line
        // read the word "Component" (FR-035).
        foreach (var itemId in new[] { "pickup-component", "deliver-component" })
        {
            var request = new WaitlistRequest { Item = itemId, InputValue = "V-EMB-2" };

            var result = WaitlistRequestTitles.ResolveLine2(
                Find(itemId),
                WaitlistRequestTitles.ResolveContext(request, ComponentJob()));

            Assert.IsTrue(result.IsResolved, $"'{itemId}' resolves its identifier from the answer the request holds.");
            Assert.AreEqual("V-EMB-2", result.Text, $"'{itemId}' names the component, not the word for the kind of request it is.");
        }
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_MaterialRequestsNameThePartTheJobCarries()
    {
        // Every Item whose identifier names `{part_number}` names the part the request is about: the material the
        // job holds where the Item is about one, and the job's own part number where it is not. Before this, no
        // source supplied the token, so the second line read the Item's own display name on every one of these
        // cards — "Coil", "Flatstock", "Work In Process (WIP)" — which is the kind of request rather than the
        // part a handler has to go and get (FR-005).
        var job = MaterialJob();

        foreach (var (itemId, expected) in new[]
        {
            ("pickup-coil", "MMC0001000"),
            ("deliver-coil", "MMC0001000"),
            ("deliver-wrong-coil", "MMC0001000"),
            ("assist-coil-turn", "MMC0001000"),
            ("deliver-flatstock", "MMF0001154"),
            ("deliver-wrong-flatstock", "MMF0001154"),
            ("assist-table-place", "PART-9004"),
            ("assist-table-remove", "PART-9004"),
            ("pickup-fg", "PART-9004"),
            ("pickup-wip", "PART-9004"),
        })
        {
            var request = new WaitlistRequest { Item = itemId };

            var result = WaitlistRequestTitles.ResolveLine2(
                Find(itemId),
                WaitlistRequestTitles.ResolveContext(request, job));

            Assert.IsTrue(result.IsResolved, $"'{itemId}' resolves its identifier from the job.");
            Assert.AreEqual(expected, result.Text, $"'{itemId}' names the part involved, never the Item's own name.");
        }
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_MergedPickupCoilNamesTheMaterialTheJobActuallyHolds()
    {
        // The merged Pickup Item covers a coil or a flatstock (D21), so which material the job holds decides what
        // its second line says — a flatstock-only job must not be handed a coil it does not have.
        var flatstockOnly = MaterialJob() with { HasCoil = false, CoilPartNumber = string.Empty };
        var request = new WaitlistRequest { Item = "pickup-coil" };

        var result = WaitlistRequestTitles.ResolveLine2(
            Find("pickup-coil"),
            WaitlistRequestTitles.ResolveContext(request, flatstockOnly));

        Assert.IsTrue(result.IsResolved);
        Assert.AreEqual("MMF0001154", result.Text);
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_ScrapRequestShowsTheTypeTheJobAlreadyDecided()
    {
        // FR-030: the scrap type is set on the job during Setup, so the card reads it rather than the Item's own
        // name. A job with no real decision is not offered the Scrap Item at all (FR-031), and this snapshot is the
        // same value that rule gates on, so visibility and the card cannot disagree.
        var request = new WaitlistRequest { Item = "pickup-scrap" };

        var result = WaitlistRequestTitles.ResolveLine2(
            Find("pickup-scrap"),
            WaitlistRequestTitles.ResolveContext(request, MaterialJob()));

        Assert.IsTrue(result.IsResolved);
        Assert.AreEqual("Steel", result.Text);
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveMaterialPartNumber_ComponentRequestsAreAboutTheComponentTheOperatorChose()
    {
        // The component Items name the component on their second line, so the part the card pictures and the part
        // it names have to be that same component. Reading the job's own part number here pictured one part and
        // named another, which left the Deliver Component card drawing the no-image placeholder while its own
        // identifier read a part that has a picture (FR-019).
        foreach (var itemId in new[] { "pickup-component", "deliver-component" })
        {
            var request = new WaitlistRequest { Item = itemId, InputValue = "A0006376159-Blank" };

            var part = WaitlistRequestTitles.ResolveMaterialPartNumber(request, ComponentJob());

            Assert.AreEqual("A0006376159-Blank", part, $"'{itemId}' is about the component the operator chose.");
        }
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveMaterialPartNumber_AComponentRequestThatChoseNothingNamesNoPart()
    {
        var request = new WaitlistRequest { Item = "deliver-component", InputValue = "   " };

        var part = WaitlistRequestTitles.ResolveMaterialPartNumber(request, ComponentJob());

        Assert.IsNull(part, "No answer is not a part: the card draws the shared placeholder rather than a guess.");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveMaterialPartNumber_AnItemWithNoRequestInHandStillNamesTheJobPart()
    {
        // The confirmation step asks before a request exists, so the Item-and-job overload has to keep answering
        // for the Items whose part comes from the job.
        var item = Find("pickup-wip");

        var part = WaitlistRequestTitles.ResolveMaterialPartNumber(item, ComponentJob());

        Assert.AreEqual("PART-9004", part, "An Item whose identifier names no captured answer still names the job's part.");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveMaterialPartNumber_JobPartRequestsKeepNamingTheJobPart()
    {
        var request = new WaitlistRequest { Item = "pickup-wip", InputValue = "IGNORED-ANSWER" };

        var part = WaitlistRequestTitles.ResolveMaterialPartNumber(request, ComponentJob());

        Assert.AreEqual("PART-9004", part, "An Item whose identifier names no component still names the job's own part.");
    }

    /// <summary>A job carrying a die, as the composition root maps it onto the wizard's snapshot.</summary>
    private static RequestJobPartAvailability DieJob() => RequestJobPartAvailability.None with
    {
        HasActiveJob = true,
        HasDie = true,
        JobPartNumber = "PART-9003",
        DieNumber = "FGT0002000",
        DieLocation = "DIE SHOP",
    };

    /// <summary>
    /// A job carrying <b>two</b> dies, so the first die the job carries is not the answer to "which die"
    /// (FR-057). The job's own primary die stays <c>FGT0002000</c> on purpose: that is the value a request that
    /// never recorded a die falls back to.
    /// </summary>
    private static RequestJobPartAvailability TwoDieJob() => DieJob().WithDies(
    (MTM_Waitlist.Module_Settings.Models.RequestDiePart[])[
        new RequestDiePart { PartNumber = "FGT0002000", Location = "DIE SHOP" },
        new RequestDiePart { PartNumber = "D-9001", Location = "PRESS BAY" },
    ]);

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_ReadsWhatTheJobCarries()
    {
        var result = WaitlistRequestTitles.ResolveLine2(
            Find("pickup-coil"),
            new RequestItemLine2Context(PartNumber: "MMC0001000"));

        Assert.IsTrue(result.IsResolved);
        Assert.AreEqual("MMC0001000", result.Text);
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_DunnageRequestShowsThePartTheOperatorChose()
    {
        // FR-048, FR-051: the request stores the part the operator ended on — one the job carried, or their
        // substitute — and the card reads it back through the template's `{dunnage_part}` token.
        var request = new WaitlistRequest
        {
            Category = "Pickup",
            Item = "pickup-dunnage",
            InputValue = "DN-STL-4",
        };

        var result = WaitlistRequestTitles.ResolveLine2(
            request.ItemDefinition,
            WaitlistRequestTitles.ResolveContext(request));

        Assert.IsTrue(result.IsResolved, "A dunnage request that carries its part resolves its identifier.");
        Assert.AreEqual("DN-STL-4", result.Text);
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_DunnageRequestShowsTheWaitlistNameTheJobRecords()
    {
        // The request stores the dunnage part number, but the card shows the waitlist name when the job carries it.
        var request = new WaitlistRequest
        {
            Category = "Pickup",
            Item = "pickup-dunnage",
            InputValue = "DN-STL-4",
        };

        var result = WaitlistRequestTitles.ResolveLine2(
            request.ItemDefinition,
            WaitlistRequestTitles.ResolveContext(request, DunnageJob()));

        Assert.IsTrue(result.IsResolved);
        Assert.AreEqual("Steel Rack", result.Text);
        Assert.IsFalse(result.Text.Contains("DN-STL-4", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_GenericDunnageRequestShowsTheRecordedWaitlistName()
    {
        var request = new WaitlistRequest
        {
            Category = "Deliver",
            Item = "deliver-dunnage",
            IsGeneric = true,
            InputValue = "DN-STL-4",
            Answers = RecordedDunnage("DN-STL-4", waitlistName: "Steel Rack"),
        };

        var result = WaitlistRequestTitles.ResolveLine2(
            request.ItemDefinition,
            WaitlistRequestTitles.ResolveContext(request));

        Assert.AreEqual("Steel Rack", result.Text);
        Assert.IsFalse(result.Text.Contains("DN-STL-4", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_DunnageRequestWithNoStoredPartShowsTheDisplayNameAndReportsTheProblem()
    {
        var request = new WaitlistRequest { Category = "Pickup", Item = "pickup-dunnage" };

        var result = WaitlistRequestTitles.ResolveLine2(
            request.ItemDefinition,
            WaitlistRequestTitles.ResolveContext(request));

        Assert.IsFalse(result.IsResolved, "Nothing was stored, so nothing may be shown as the identifier.");
        Assert.AreEqual(
            RequestItemLine2Resolver.ResolveDisplayName(Find("pickup-dunnage")!),
            result.Text,
            "The Item's own display name stands in, never a blank and never an invented part.");
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Problem), "The configuration problem is stated, not hidden (FR-026).");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveContext_HandsTheDunnageTokenOnlyToAnItemThatAsksForIt()
    {
        // The mapping is keyed on the Item's own template, so a captured answer is never handed to a token that
        // Item does not use: pickup-coil's identifier is the job's part number, which this request does not hold.
        var coil = new WaitlistRequest { Category = "Pickup", Item = "pickup-coil", InputValue = "MMC0001000" };

        var context = WaitlistRequestTitles.ResolveContext(coil);

        Assert.IsNull(context.DunnagePart, "An Item that does not name the dunnage token must not be handed one.");
        Assert.IsNull(context.Component, "An Item that does not name the component token must not be handed one.");
        Assert.AreEqual("MMC0001000", context.Answer, "The captured answer is still available to the tokens it belongs to.");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_UnresolvableTokenRendersTheDisplayNameAndReportsTheProblem()
    {
        // A job-derived token the request does not carry is reported, never invented and never blank (FR-026).
        var result = WaitlistRequestTitles.ResolveLine2(Find("pickup-coil"), new RequestItemLine2Context());

        Assert.IsFalse(result.IsResolved, "A token with no source must be reported as unresolved.");
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Text), "The card must never be left with a blank identifier.");
        Assert.AreEqual(
            RequestItemLine2Resolver.ResolveDisplayName(Find("pickup-coil")!),
            result.Text,
            "An unresolvable template renders the Item's own display name.");
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Problem), "The configuration problem must be stated, not hidden.");
        Assert.IsFalse(
            result.Problem.StartsWith("RequestItem", StringComparison.Ordinal),
            "The report is plain language, never a bare resource key.");
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_ResolveLine2_WithNoItemReportsTheProblemRatherThanInventingAnIdentifier()
    {
        var result = WaitlistRequestTitles.ResolveLine2(null, new RequestItemLine2Context(Answer: "anything"));

        Assert.IsFalse(result.IsResolved);
        Assert.AreEqual(string.Empty, result.Text);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Problem));
    }

    [TestMethod]
    public void Model_WaitlistRequestTitlesTests_TheResolverExposesNoLegacyPairOverload()
    {
        // FR-003/FR-023: no (requestType, subtype) entry point may exist for the card's lines.
        var overloads = typeof(WaitlistRequestTitles)
            .GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(method => method.GetParameters().Any(parameter => parameter.ParameterType == typeof(string)))
            .Select(method => method.Name)
            .ToArray();

        Assert.AreEqual(
            0,
            overloads.Length,
            $"WaitlistRequestTitles still exposes a string-keyed entry point ({string.Join(", ", overloads)}), which is the retired type/subtype path coming back.");
    }

    private static RequestItemDefinition? Find(string itemId) => RequestItemCatalog.FindById(itemId);
}
