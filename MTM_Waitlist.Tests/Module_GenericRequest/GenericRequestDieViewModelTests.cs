using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.ViewModels;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The die step's search: what it asks, what each answer draws, and when it will not advance
/// (020-generic-wc-die-search FR-001, FR-002, FR-004, FR-005, FR-007, FR-010, FR-013).
/// </summary>
/// <remarks>
/// The step is driven through the seam every screen uses, so a test says what Infor Visual answered and reads back
/// what the screen would draw. Nothing here reads a job, because a generic die request has none.
/// </remarks>
[TestClass]
public sealed class GenericRequestDieViewModelTests
{
    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_EnteringTheStepAsksNothingAndKeepsTheBoxUsable()
    {
        var (viewModel, data, _) = Create(
            GenericRequestStepResult<GenericRequestDieOption>.Empty(DateTimeOffset.UtcNow));

        Assert.IsTrue(
            viewModel.IsPopulated,
            "nothing has been asked yet, so nothing may be claimed: an empty presentation takes the search box "
            + "away with the body, which left the step with no way to search at all");
        Assert.AreEqual(0, data.DieSearches.Count, "entering the step asks no question, because the box is empty");
        Assert.IsFalse(viewModel.HasNoMatch, "no search has run, so no search can have missed");
        Assert.AreEqual(string.Empty, viewModel.CountText);
        Assert.AreEqual(0, viewModel.Options.Count);
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_ABlankSearchAsksNothingAndClaimsNothing()
    {
        var (viewModel, data, _) = Create(
            GenericRequestStepResult<GenericRequestDieOption>.Empty(DateTimeOffset.UtcNow));

        viewModel.SearchText = "   ";
        await viewModel.LoadAsync();

        Assert.AreEqual(0, data.DieSearches.Count, "a blank box is not a question");
        Assert.IsTrue(viewModel.IsPopulated);
        Assert.IsFalse(viewModel.HasNoMatch, "an unasked question is not a miss");
        Assert.IsFalse(viewModel.HasHint, "there is no list to choose from, so there is nothing to choose");
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_ATermMatchingNothingKeepsTheStepAndSaysSo()
    {
        var (viewModel, _, navigator) = Create(
            GenericRequestStepResult<GenericRequestDieOption>.Empty(DateTimeOffset.UtcNow));

        viewModel.SearchText = "FGT9999-99";
        await viewModel.LoadAsync();

        Assert.IsTrue(
            viewModel.IsPopulated,
            "a miss is said inside the step, beside the box that can search again, because the frame's empty "
            + "presentation takes that box away with the body");
        Assert.IsTrue(viewModel.HasNoMatch, "the miss is still stated, so a quiet list cannot pass for a search that never ran");
        Assert.IsFalse(
            viewModel.ContinueCommand.CanExecute(null),
            "A step that matched nothing never advances (FR-002, FR-013).");
        Assert.AreEqual(0, navigator.Visited.Count);
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_AFailedSearchTakesTheBodyAndOffersTheRetry()
    {
        var (viewModel, _, _) = Create(
            GenericRequestStepResult<GenericRequestDieOption>.Unavailable(DateTimeOffset.UtcNow));

        viewModel.SearchText = "FGT0602-01";
        await viewModel.LoadAsync();

        Assert.IsTrue(viewModel.IsUnavailable, "a read that failed is reported, and the frame offers the retry (FR-005)");
        Assert.IsFalse(viewModel.HasNoMatch, "a failed read proves nothing about the die, so it is never a miss");
        Assert.IsFalse(
            string.IsNullOrWhiteSpace(viewModel.AttemptedAtDisplay),
            "the failed read says when it was attempted, which is what the retry line reads");
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_ASearchThatMatchesDrawsTheCountAndTheHint()
    {
        var (viewModel, _, _) = Create(
            GenericRequestStepResult<GenericRequestDieOption>.Populated(
                (MTM_Waitlist.GenericRequest.Models.GenericRequestDieOption[])[Die("FGT0602-01", "DIE", "U-B0-01")],
                DateTimeOffset.UtcNow));

        viewModel.SearchText = "FGT0602";
        await viewModel.LoadAsync();

        Assert.IsTrue(viewModel.IsPopulated);
        Assert.IsTrue(viewModel.HasSearched);
        Assert.IsFalse(viewModel.HasNoMatch);
        Assert.AreEqual(1, viewModel.MatchCount);
        Assert.IsTrue(viewModel.HasCount);
        Assert.IsTrue(viewModel.Options[0].IsSelected, "one die is offered by default, so the common case is one click");
        Assert.IsFalse(viewModel.HasHint, "a die is already marked, so the step has nothing to explain");
        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null), "one die on offer is enough to continue (FR-006)");
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_ContinueNeedsADieMarked()
    {
        var (viewModel, _, _) = Create(
            GenericRequestStepResult<GenericRequestDieOption>.Populated(
                (MTM_Waitlist.GenericRequest.Models.GenericRequestDieOption[])[Die("FGT0602-01", "DIE", "U-B0-01"), Die("FGT0602-02", "DIE TWO", string.Empty)],
                DateTimeOffset.UtcNow));

        viewModel.SearchText = "FGT0602";
        await viewModel.LoadAsync();

        Assert.IsTrue(
            viewModel.ContinueCommand.CanExecute(null),
            "One die is offered by default, so the step is already answerable (FR-006).");
        Assert.IsFalse(viewModel.HasHint);

        viewModel.Options[0].IsSelected = false;

        Assert.IsFalse(viewModel.ContinueCommand.CanExecute(null), "No die chosen does not advance (FR-013).");
        Assert.IsTrue(viewModel.HasHint, "The step says why it cannot continue.");
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_AnUnreachableSourceKeepsTheTermAndOffersRetry()
    {
        var (viewModel, data, _) = Create(
            GenericRequestStepResult<GenericRequestDieOption>.Unavailable(DateTimeOffset.UtcNow));

        viewModel.SearchText = "FGT0602-01";
        await viewModel.LoadAsync();

        Assert.IsTrue(viewModel.IsUnavailable, "An unreachable source is reported, never substituted (FR-005).");
        Assert.IsNotNull(viewModel.AttemptedAtUtc, "The attempt time is what the requester is shown.");
        Assert.IsFalse(viewModel.ContinueCommand.CanExecute(null));
        Assert.AreEqual("FGT0602-01", viewModel.SearchText, "The typed term is kept for the retry (FR-005).");

        data.Dies = GenericRequestStepResult<GenericRequestDieOption>.Populated(
            (MTM_Waitlist.GenericRequest.Models.GenericRequestDieOption[])[Die("FGT0602-01", "DIE", "U-B0-01")],
            DateTimeOffset.UtcNow);
        await viewModel.RetryCommand.ExecuteAsync(null);

        CollectionAssert.AreEqual(
            new[] { "FGT0602-01", "FGT0602-01" },
            data.DieSearches.ToArray(),
            "Retry asks the same question rather than a blank one (FR-005).");
        Assert.IsTrue(viewModel.IsPopulated);
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_ChoosingSeveralDiesRecordsEveryOneInOrder()
    {
        var (viewModel, _, navigator) = Create(
            GenericRequestStepResult<GenericRequestDieOption>.Populated(
                (MTM_Waitlist.GenericRequest.Models.GenericRequestDieOption[])[
                    Die("FGT0602-01", "DIE", "U-B0-01"),
                    Die("FGT0602-02", "DIE TWO", "U-B0-02"),
                    Die("FGT0603-01", "DIE THREE", "U-B1-01"),
                ],
                DateTimeOffset.UtcNow));

        viewModel.SearchText = "FGT0602";
        await viewModel.LoadAsync();
        viewModel.Options[2].IsSelected = true;
        await viewModel.ContinueCommand.ExecuteAsync(null);

        var draft = navigator.Draft;
        CollectionAssert.AreEqual(
            new[] { "FGT0602-01", "FGT0603-01" },
            draft.SelectedDies.Select(die => die.DieNumber).ToArray(),
            "Every chosen die is kept, in the order the requester chose them (FR-010), and a second click adds to the die already offered");
        Assert.AreEqual("FGT0602-01", draft.DieNumber, "The first chosen die is the one a single-die screen reads.");
        Assert.AreEqual(GenericRequestStep.Summary, navigator.CurrentStep);
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_AFuzzyPartSearchAsksForTheExactPartBeforeShowingItsDies()
    {
        var data = new StubGenericRequestStepData
        {
            DieParts = GenericRequestStepResult<GenericRequestDiePartOption>.Populated(
                new[]
                {
                    new GenericRequestDiePartOption("21-28841-006", 2, string.Empty, string.Empty),
                    new GenericRequestDiePartOption("21-28841-007", 1, "FGT0150-01", "R-A0-22"),
                },
                DateTimeOffset.UtcNow),
            Dies = GenericRequestStepResult<GenericRequestDieOption>.Populated(
                new[]
                {
                    new GenericRequestDieOption("FGT0151-01", "Form Die", "R-A0-23")
                    {
                        PartNumber = "21-28841-006",
                    },
                },
                DateTimeOffset.UtcNow),
        };
        var navigator = new StubGenericRequestNavigator();
        navigator.Draft.RequiresDie = true;
        var viewModel = new GenericRequestDieViewModel(data, navigator);

        viewModel.SearchText = "21-28841";
        await viewModel.LoadAsync();

        Assert.IsTrue(viewModel.IsChoosingPart, "a fuzzy part term asks for the exact part first");
        CollectionAssert.AreEqual(
            new[] { "21-28841-006", "21-28841-007" },
            viewModel.PartOptions.Select(part => part.PartNumber).ToArray());
        Assert.AreEqual(0, viewModel.Options.Count, "no dies are shown until the exact part is chosen");
        Assert.IsFalse(viewModel.ContinueCommand.CanExecute(null));
        Assert.AreEqual(0, data.DieSearches.Count, "no die read runs for a fuzzy part term");

        await viewModel.SelectPartAsync(viewModel.PartOptions[0]);

        Assert.IsFalse(viewModel.IsChoosingPart);
        Assert.AreEqual("21-28841-006", viewModel.SearchText, "the exact part number is what the dies were read for");
        CollectionAssert.AreEqual(new[] { "21-28841-006" }, data.DieSearches.ToArray());
        Assert.AreEqual("21-28841-006", viewModel.Options[0].PartNumber);
        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null));

        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual("21-28841-006", navigator.Draft.SelectedDies.Single().PartNumber);
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_ADraftCarryingTheDefaultDieIsNotASeededChoice()
    {
        var (viewModel, _, navigator) = Create(
            GenericRequestStepResult<GenericRequestDieOption>.Empty(DateTimeOffset.UtcNow));
        navigator.Draft.SelectedDies.Add(
            new GenericRequestDieOption("FGT0001-01", "Die still needs location", "S-A1-10"));
        navigator.Draft.DieNumber = "FGT0001-01";

        await viewModel.LoadAsync();

        Assert.IsFalse(
            viewModel.ContinueCommand.CanExecute(null),
            "FGT0001-01 is the default for an unentered die, so it cannot be carried forward as an answer.");
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_AnIntermediateTermsDefaultIsDroppedWhenTheFinalSearchNoLongerReturnsIt()
    {
        var data = new StubGenericRequestStepData
        {
            Dies = GenericRequestStepResult<GenericRequestDieOption>.Populated(
                new[] { Die("FGT0021-01", "DIE", "DD-F0-01") },
                DateTimeOffset.UtcNow),
        };
        var navigator = new StubGenericRequestNavigator();
        navigator.Draft.RequiresDie = true;
        var viewModel = new GenericRequestDieViewModel(data, navigator);

        viewModel.SearchText = "FGT0021";
        await viewModel.LoadAsync();
        Assert.IsTrue(viewModel.Options[0].IsSelected, "the first match of the intermediate term is offered by default");

        data.Dies = GenericRequestStepResult<GenericRequestDieOption>.Populated(
            new[]
            {
                Die("FGT0150-01", "DIE A", "R-A0-22"),
                Die("FGT0151-01", "DIE B", "R-A0-23"),
                Die("FGT0152-01", "DIE C", "R-A0-20"),
            },
            DateTimeOffset.UtcNow);
        viewModel.SearchText = "FGT015";
        await viewModel.SearchCommand.ExecuteAsync(null);

        viewModel.ToggleDieCommand.Execute(viewModel.Options.Single(option => option.DieNumber == "FGT0151-01"));
        await viewModel.ContinueCommand.ExecuteAsync(null);

        CollectionAssert.AreEqual(
            new[] { "FGT0151-01" },
            navigator.Draft.SelectedDies.Select(die => die.DieNumber).ToArray(),
            "only the die the requester clicked is carried into the request; an auto-offered die from an earlier "
            + "term that the final search no longer returns is not a choice");
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_ClickingSeveralDiesKeepsEveryOneChosenByTheRequester()
    {
        var (viewModel, _, navigator) = Create(
            GenericRequestStepResult<GenericRequestDieOption>.Populated(
                new[]
                {
                    Die("FGT0602-01", "DIE", "U-B0-01"),
                    Die("FGT0602-02", "DIE TWO", "U-B0-02"),
                    Die("FGT0603-01", "DIE THREE", "U-B1-01"),
                },
                DateTimeOffset.UtcNow));

        viewModel.SearchText = "FGT0602";
        await viewModel.LoadAsync();
        viewModel.ToggleDieCommand.Execute(viewModel.Options[1]);

        CollectionAssert.AreEqual(
            new[] { "FGT0602-02" },
            viewModel.Options.Where(option => option.IsSelected).Select(option => option.DieNumber).ToArray(),
            "clicking a different die replaces the default the search offered");

        viewModel.ToggleDieCommand.Execute(viewModel.Options[2]);
        await viewModel.ContinueCommand.ExecuteAsync(null);

        CollectionAssert.AreEqual(
            new[] { "FGT0602-02", "FGT0603-01" },
            navigator.Draft.SelectedDies.Select(die => die.DieNumber).ToArray(),
            "a requester who clicks several dies still gets every one of them (FR-006, FR-010)");
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_AChosenDieStaysMarkedWhenALaterSearchReturnsIt()
    {
        var (viewModel, data, _) = Create(
            GenericRequestStepResult<GenericRequestDieOption>.Populated(
                (MTM_Waitlist.GenericRequest.Models.GenericRequestDieOption[])[Die("FGT0602-01", "DIE", "U-B0-01")],
                DateTimeOffset.UtcNow));

        viewModel.SearchText = "FGT0602";
        await viewModel.LoadAsync();
        viewModel.Options[0].IsSelected = true;

        data.Dies = GenericRequestStepResult<GenericRequestDieOption>.Populated(
            (MTM_Waitlist.GenericRequest.Models.GenericRequestDieOption[])[Die("FGT0602-01", "DIE", "U-B0-01"), Die("FGT0603-01", "ANOTHER", "U-B1-01")],
            DateTimeOffset.UtcNow);
        viewModel.SearchText = "FGT";
        await viewModel.SearchCommand.ExecuteAsync(null);

        Assert.IsTrue(
            viewModel.Options.Single(option => option.DieNumber == "FGT0602-01").IsSelected,
            "Narrowing or widening the search never drops a choice (FR-010).");
        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_TheCountIsWhatTheReadAnswered()
    {
        var (viewModel, _, _) = Create(
            GenericRequestStepResult<GenericRequestDieOption>.Populated(
                (MTM_Waitlist.GenericRequest.Models.GenericRequestDieOption[])[
                    Die("FGT0602-01", "DIE", "U-B0-01"),
                    Die("FGT0602-02", "DIE TWO", "U-B0-02"),
                ],
                DateTimeOffset.UtcNow));

        viewModel.SearchText = "FGT0602";
        await viewModel.LoadAsync();

        Assert.AreEqual(2, viewModel.MatchCount);
        Assert.IsTrue(viewModel.HasCount);
        Assert.IsFalse(
            string.IsNullOrWhiteSpace(viewModel.CountText),
            "The number of matches is drawn above the list (FR-007).");
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_ADieWithNoLocationDrawsTheStepsOwnWording()
    {
        var (viewModel, _, _) = Create(
            GenericRequestStepResult<GenericRequestDieOption>.Populated(
                (MTM_Waitlist.GenericRequest.Models.GenericRequestDieOption[])[Die("FGT0602-01", "DIE", string.Empty)],
                DateTimeOffset.UtcNow));

        viewModel.SearchText = "FGT0602";
        await viewModel.LoadAsync();

        Assert.IsFalse(
            string.IsNullOrWhiteSpace(viewModel.Options[0].LocationText),
            "A die with no recorded location says so rather than drawing blank (FR-006).");
        Assert.AreEqual(string.Empty, viewModel.Options[0].Location);
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_TypingAloneAsksNothingUntilTheBoxLosesFocus()
    {
        var data = new StubGenericRequestStepData
        {
            DieParts = GenericRequestStepResult<GenericRequestDiePartOption>.Populated(
                new[] { new GenericRequestDiePartOption("21-28841-006", 2, string.Empty, string.Empty) },
                DateTimeOffset.UtcNow),
        };
        var navigator = new StubGenericRequestNavigator();
        navigator.Draft.RequiresDie = true;
        var viewModel = new GenericRequestDieViewModel(data, navigator);

        const string Term = "21-28841";
        for (var length = 1; length <= Term.Length; length++)
        {
            viewModel.NoteTypedTerm(Term[..length]);
        }

        Assert.AreEqual(0, data.DieSearches.Count, "typing asks nothing for a die term");
        Assert.AreEqual(0, data.DiePartSearches.Count, "typing asks nothing for a part term");
        Assert.AreEqual(Term, viewModel.SearchText);
        Assert.AreEqual(0, viewModel.PartOptions.Count);
        Assert.AreEqual(0, viewModel.Options.Count);

        await viewModel.SearchOnFocusLostAsync();

        CollectionAssert.AreEqual(new[] { Term }, data.DiePartSearches.ToArray());
        Assert.AreEqual(1, viewModel.PartOptions.Count, "the part matches appear once the box loses focus");

        await viewModel.SearchOnFocusLostAsync();

        Assert.AreEqual(1, data.DiePartSearches.Count, "leaving the box again does not repeat the same read");
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_FocusLeavingTheBoxReadsADieTermWithoutChoosingIt()
    {
        var data = new StubGenericRequestStepData
        {
            Dies = GenericRequestStepResult<GenericRequestDieOption>.Populated(
                new[] { Die("FGT0602-01", "DIE", "U-B0-01") },
                DateTimeOffset.UtcNow),
        };
        var navigator = new StubGenericRequestNavigator();
        navigator.Draft.RequiresDie = true;
        var viewModel = new GenericRequestDieViewModel(data, navigator);

        viewModel.NoteTypedTerm("FGT0602");
        await viewModel.SearchOnFocusLostAsync();

        CollectionAssert.AreEqual(new[] { "FGT0602" }, data.DieSearches.ToArray());
        Assert.AreEqual(1, viewModel.Options.Count);
        Assert.AreEqual(0, navigator.Visited.Count, "losing focus searches; it does not leave the step");
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestDieViewModelTests_FocusLeavingABlankBoxClearsTheLastResults()
    {
        var data = new StubGenericRequestStepData
        {
            Dies = GenericRequestStepResult<GenericRequestDieOption>.Populated(
                new[] { Die("FGT0602-01", "DIE", "U-B0-01") },
                DateTimeOffset.UtcNow),
        };
        var navigator = new StubGenericRequestNavigator();
        navigator.Draft.RequiresDie = true;
        var viewModel = new GenericRequestDieViewModel(data, navigator);

        viewModel.NoteTypedTerm("FGT0602");
        await viewModel.SearchOnFocusLostAsync();
        viewModel.NoteTypedTerm(string.Empty);
        await viewModel.SearchOnFocusLostAsync();

        Assert.AreEqual(0, viewModel.Options.Count);
        Assert.IsFalse(viewModel.HasSearched);
        Assert.IsFalse(viewModel.HasNoMatch);
    }

    private static GenericRequestDieOption Die(string number, string description, string location) =>
        new(number, description, location);

    private static (
        GenericRequestDieViewModel ViewModel,
        StubGenericRequestStepData Data,
        StubGenericRequestNavigator Navigator) Create(GenericRequestStepResult<GenericRequestDieOption> dies)
    {
        var data = new StubGenericRequestStepData { Dies = dies };
        var navigator = new StubGenericRequestNavigator();

        // The step only exists in a flow whose chosen item asks for a die, so the draft says so.
        navigator.Draft.RequiresDie = true;

        return (new GenericRequestDieViewModel(data, navigator), data, navigator);
    }
}
