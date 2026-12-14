using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Startup.Models;
using MTM_Waitlist.Module_Startup.Services;
using MTM_Waitlist.Module_Startup.ViewModels;

namespace MTM_Waitlist.Tests.Module_Startup.ViewModels;

/// <summary>
/// The launch window's state: a line appears as the launch writes it, the count is derived rather than stored, and
/// a stop states its cause rather than leaving a step number on screen
/// (`contracts/launch-step-contract.md` §3, §4; FR-002, FR-004).
/// </summary>
/// <remarks>
/// The feed is the real one rather than a double, because the view model's whole contract is that it draws what
/// the feed holds and adds nothing of its own. A double here would let the two disagree in exactly the way the
/// real pair cannot.
/// </remarks>
[TestClass]
public sealed class SplashViewModelTests
{
    [TestMethod]
    public void ViewModel_SplashViewModelTests_EntryAppended_BeforeTheSurfaceAppearedLeavesTheWorkUnderWayOnItsSingleLine()
    {
        // Arrange: a launch that is already under way when the window appears has lines the window never saw.
        var feed = new LaunchActivityFeed();
        feed.Append(Line("read-local-settings", LaunchFeedEntryKind.StepStarted, "Reading this computer's saved settings", null, null));
        feed.Append(Line("read-local-settings", LaunchFeedEntryKind.StepCompleted, "This computer's saved settings name the store it reaches.", null, true));
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepStarted, "Contacting the store", "the store", null));

        // Act
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        // Assert: the surface catches up to the work under way rather than replaying what has already finished.
        Assert.AreEqual("Contacting the store", viewModel.CurrentStep);
        Assert.IsTrue(
            viewModel.IsWaitingOnSomethingRemote,
            "the step under way is reaching for the store, so the line says so (FR-039)");
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_EntryAppended_PutsTheWorkUnderWayOnTheLineBeforeItHasFinished()
    {
        // Arrange: the line a step's own announcement produces, with nothing after it yet. This is the shape a
        // stalled launch leaves behind, and it is the case the surface exists for (US1 scenario 1).
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        // Act
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepStarted, "Contacting the store", "the store", null));

        // Assert: the line is there while the step is still running, so a stall has a name attached to it.
        Assert.AreEqual("Contacting the store", viewModel.CurrentStep);
        Assert.IsTrue(
            viewModel.IsWaitingOnSomethingRemote,
            "the step named the store, so the bar shows movement rather than a proportion");
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_AStepThatReportsItsOwnWork_ShowsItBeneathItsNameAndClearsItWhenTheStepEnds()
    {
        // Arrange
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        feed.Append(Line("picture-cache", LaunchFeedEntryKind.StepStarted, "Refreshing the picture copies", "the picture share", null));

        // Act: the picture refresh says what its walk has done so far.
        feed.Append(Line(
            "picture-cache",
            LaunchFeedEntryKind.SubOperation,
            "dunnage pictures: 24 copied, 174 checked",
            "the picture share",
            null));

        // Assert: the movement is drawn, and the step keeps its own line above it.
        Assert.AreEqual("dunnage pictures: 24 copied, 174 checked", viewModel.ProgressDetail);
        Assert.AreEqual(Microsoft.UI.Xaml.Visibility.Visible, viewModel.ProgressDetailVisibility);
        Assert.AreEqual("Refreshing the picture copies", viewModel.CurrentStep);

        // Act: the step ends, so the detail it was reporting is no longer true.
        feed.Append(Line("picture-cache", LaunchFeedEntryKind.StepCompleted, "The picture copies were refreshed.", "the picture share", true));

        Assert.AreEqual(string.Empty, viewModel.ProgressDetail);
        Assert.AreEqual(Microsoft.UI.Xaml.Visibility.Collapsed, viewModel.ProgressDetailVisibility);
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_ASubOperationForAnotherStep_DoesNotSpeakForTheStepUnderWay()
    {
        // Arrange
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);
        feed.Append(Line("picture-cache", LaunchFeedEntryKind.StepStarted, "Refreshing the picture copies", "the picture share", null));

        // Act: a line belonging to a step that is not the one in flight.
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.SubOperation, "the store answered", "the store", null));

        // Assert
        Assert.AreEqual(string.Empty, viewModel.ProgressDetail, "only the step under way can say what it is doing");
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_DuringConcurrentSteps_NamesTheOneStillRunningRatherThanTheOneThatStartedLast()
    {
        // Arrange: the first-contact group starts the picture refresh, the machine's identity and the store contact
        // together. The two quick members finish and the picture walk is still going, which is the run that read as
        // "hangs on contacting the store" (owner report, 2026-12-01).
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        feed.Append(Line("picture-cache", LaunchFeedEntryKind.StepStarted, "Refreshing the picture copies", "the picture share", null));
        feed.Append(Line("read-hardware-identity", LaunchFeedEntryKind.StepStarted, "Reading this computer's identity", null, null));
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepStarted, "Contacting the store", "the store", null));

        // Act: the store answered at once, so it is no longer what the launch is waiting on.
        feed.Append(Line("read-hardware-identity", LaunchFeedEntryKind.StepCompleted, "Read.", null, true));
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepCompleted, "The store answered.", "the store", true));

        // Assert: the surface names the work that is actually still running, and the bar keeps moving for it.
        Assert.AreEqual(
            "Refreshing the picture copies",
            viewModel.CurrentStep,
            "the surface named a step that had already finished, so a slow picture walk reads as a store that will not answer");
        Assert.IsTrue(
            viewModel.IsWaitingOnSomethingRemote,
            "the picture walk is still waiting on the share, so the bar has to keep moving");
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_DuringConcurrentSteps_ShowsWhatARunningStepReportsEvenWhenAnotherStepStartedAfterIt()
    {
        // Arrange: two members of one group are in flight, and the earlier one is the one that reports as it goes.
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        feed.Append(Line("picture-cache", LaunchFeedEntryKind.StepStarted, "Refreshing the picture copies", "the picture share", null));
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepStarted, "Contacting the store", "the store", null));

        // Act
        feed.Append(Line("picture-cache", LaunchFeedEntryKind.SubOperation, "dunnage pictures: 24 copied, 174 checked", "the picture share", null));

        // Assert: the count belongs to a step that is still running, so the surface must not withhold it.
        Assert.AreEqual("dunnage pictures: 24 copied, 174 checked", viewModel.ProgressDetail);
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_WhenTheStepBeingNamedEnds_MovesToTheOneStillInFlight()
    {
        // Arrange
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        feed.Append(Line("picture-cache", LaunchFeedEntryKind.StepStarted, "Refreshing the picture copies", "the picture share", null));
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepStarted, "Contacting the store", "the store", null));

        // Act: the picture walk ends first, so the store contact is what the launch is waiting on now.
        feed.Append(Line("picture-cache", LaunchFeedEntryKind.StepCompleted, "The picture copies were refreshed.", "the picture share", true));

        // Assert
        Assert.AreEqual("Contacting the store", viewModel.CurrentStep);
        Assert.IsTrue(viewModel.IsWaitingOnSomethingRemote);

        // Act: the last member ends, and the name stays rather than blanking between one step and the next.
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepCompleted, "The store answered.", "the store", true));

        Assert.AreEqual("Contacting the store", viewModel.CurrentStep);
        Assert.IsFalse(viewModel.IsWaitingOnSomethingRemote);
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_StepProgress_FollowsTheCurrentStepsReportedProportionAndClearsWhenItEnds()
    {
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        feed.Append(Line("picture-cache", LaunchFeedEntryKind.StepStarted, "Refreshing the picture copies", "the picture share", null));
        feed.Append(Line(
            "picture-cache",
            LaunchFeedEntryKind.SubOperation,
            "dunnage pictures: 50 copied, 150 checked",
            "the picture share",
            null) with
        {
            ProgressPercent = 75d,
        });

        Assert.AreEqual(75d, viewModel.StepProgressValue, "the step's bar is filled by its own reported proportion");
        Assert.IsTrue(viewModel.IsStepVisible);

        feed.Append(Line("picture-cache", LaunchFeedEntryKind.StepCompleted, "The picture copies were refreshed.", "the picture share", true));

        Assert.AreEqual(0d, viewModel.StepProgressValue, "the finished step's bar is cleared with its detail");
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_Progress_IsDerivedSoItCannotDisagreeWithTheLinesBesideIt()
    {
        // Arrange
        var catalog = new LaunchStepCatalog();
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(catalog, feed);

        // Act
        feed.Append(Line("read-local-settings", LaunchFeedEntryKind.StepCompleted, "Read.", null, true));

        // Assert: one step ended, and the length is the sequence's own rather than a figure stored here. The
        // caption a person reads is worded by the resource file, so what is asserted is the pair of numbers it is
        // built from — those are the part that could disagree with the lines beside it.
        Assert.AreEqual(1d, viewModel.ProgressValue, "the bar stands where the count of ended steps puts it");
        Assert.AreEqual((double)catalog.TotalCount, viewModel.ProgressMaximum, "the bar's length is the sequence's own");
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_ProgressPercent_ReadsTheSameTwoFiguresTheBarDraws()
    {
        // Arrange
        var catalog = new LaunchStepCatalog();
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(catalog, feed);

        // Act: two steps ended out of however many the sequence holds.
        feed.Append(Line("read-local-settings", LaunchFeedEntryKind.StepCompleted, "Read.", null, true));
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepCompleted, "The store answered.", "the store", true));

        // Assert: the number is taken from the bar's own two figures, so a bar that moved without the number would
        // be the only way for the two to disagree.
        var expected = (int)Math.Round(viewModel.ProgressValue / viewModel.ProgressMaximum * 100d);
        Assert.AreEqual(
            string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0}%", expected),
            viewModel.ProgressPercentText);
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_ProgressPercent_IsAnnouncedWhenTheBarMoves()
    {
        // Arrange: the surface binds the number, so a bar that moved without announcing it would leave a stale
        // percentage on screen for the rest of the launch.
        var catalog = new LaunchStepCatalog();
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(catalog, feed);

        var announced = new List<string?>();
        viewModel.PropertyChanged += (_, args) => announced.Add(args.PropertyName);

        // Act
        feed.Append(Line("read-local-settings", LaunchFeedEntryKind.StepCompleted, "Read.", null, true));

        // Assert
        CollectionAssert.Contains(
            announced,
            nameof(SplashViewModel.ProgressPercentText),
            "the percentage was not announced when the bar moved.");
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_Progress_CountsEachStepOnceEvenWhenItWasRepeated()
    {
        // Arrange: a retried step writes a second terminal line, and the progress must not run past the total.
        var catalog = new LaunchStepCatalog();
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(catalog, feed);

        // Act
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepFailed, "The store did not answer.", "the store", false));
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepCompleted, "The store answered.", "the store", true));

        // Assert
        Assert.AreEqual(1d, viewModel.ProgressValue, "a retried step is counted once, not twice");
        Assert.AreEqual((double)catalog.TotalCount, viewModel.ProgressMaximum);
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_IsWaitingOnSomethingRemote_WhileAStepReachesForSomethingElsewhereIsTrue()
    {
        // Arrange: a step that names what it is about is one that waits on something this computer does not hold.
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        // Act
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepStarted, "Contacting the store", "the store", null));

        // Assert: the surface shows movement rather than a proportion, and names the step it is on.
        Assert.IsTrue(viewModel.IsWaitingOnSomethingRemote, "a step reaching for the store can stall with no progress to report");
        Assert.AreEqual("Contacting the store", viewModel.CurrentStep);
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_IsWaitingOnSomethingRemote_ForAStepThatTouchesNothingElsewhereIsFalse()
    {
        // Arrange: reading this computer's own name reaches nothing that can stall.
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        // Act
        feed.Append(Line("read-hardware-identity", LaunchFeedEntryKind.StepStarted, "Reading this computer's identity", null, null));

        // Assert
        Assert.IsFalse(viewModel.IsWaitingOnSomethingRemote);
        Assert.AreEqual("Reading this computer's identity", viewModel.CurrentStep);
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_IsWaitingOnSomethingRemote_OnceThatStepEndsIsFalse()
    {
        // Arrange
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepStarted, "Contacting the store", "the store", null));

        // Act
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepCompleted, "The store answered.", "the store", true));

        // Assert: a bar left sweeping after its step has finished reads as a step that is still running.
        Assert.IsFalse(viewModel.IsWaitingOnSomethingRemote);
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_IsWaitingOnSomethingRemote_WhenAnEarlierStepEndsDoesNotEndTheStepUnderWay()
    {
        // Arrange: a completion line for a step that is no longer the one in flight must not stop the wait.
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepStarted, "Contacting the store", "the store", null));

        // Act: a late line about an earlier step.
        feed.Append(Line("read-local-settings", LaunchFeedEntryKind.StepCompleted, "Read.", null, true));

        // Assert
        Assert.IsTrue(viewModel.IsWaitingOnSomethingRemote, "only the step actually in flight may end its own wait");
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_Apply_WhenAStepFailsStatesItsCauseRatherThanAStepNumber()
    {
        // Arrange
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        // Act
        feed.Append(Line(
            "store-reachability",
            LaunchFeedEntryKind.StepFailed,
            "Contacting the store did not finish within the 15 second(s) it is allowed.",
            "the store",
            false));

        // Assert: the strip repeats the cause the failing line carries, and it is not the step's id or its
        // position, because a person cannot act on either (FR-004).
        Assert.AreEqual(
            "Contacting the store did not finish within the 15 second(s) it is allowed.",
            viewModel.Diagnosis);
        Assert.IsNotNull(viewModel.DiagnosedLine, "the diagnosis is not carried on the line that caused it");
        Assert.AreEqual("the store", viewModel.DiagnosedLine!.Target);
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_Apply_AfterAStopKeepsTheCauseItFirstStated()
    {
        // Arrange
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepFailed, "The store did not answer.", "the store", false));

        // Act: a later line reports something else that went wrong, which a retry or a best-effort step will do.
        feed.Append(Line("picture-cache", LaunchFeedEntryKind.StepFailed, "The picture share could not be read.", "the picture share", false));

        // Assert: the cause the person is reading does not change under them while they act on it.
        Assert.AreEqual("The store did not answer.", viewModel.Diagnosis);
        Assert.AreEqual("the store", viewModel.DiagnosedLine!.Target, "the strip stopped naming the line that stopped the launch");
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_Apply_WhileTheLaunchIsGoingOffersNoCauseAtAll()
    {
        // Arrange
        var feed = new LaunchActivityFeed();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        // Act
        feed.Append(Line("store-reachability", LaunchFeedEntryKind.StepCompleted, "The store answered.", "the store", true));

        // Assert: a line that simply worked is not dressed up as a fault, so the strip stays empty (FR-005).
        Assert.IsNull(viewModel.Diagnosis);
        Assert.IsNull(viewModel.DiagnosedLine);
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_EntryAppended_IsHandedToTheSurfaceThreadForEveryLine()
    {
        // Arrange: a launch step's continuation runs off the surface's thread, so the surface's own marshaller is
        // the only thing standing between the feed and an update from the wrong thread.
        var feed = new LaunchActivityFeed();
        var marshalled = new List<string>();
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed)
        {
            UiThreadMarshaller = work =>
            {
                marshalled.Add("marshalled");
                work();
            },
        };

        // Act
        feed.Append(Line("read-local-settings", LaunchFeedEntryKind.StepStarted, "Reading this computer's saved settings", null, null));
        feed.Append(Line("read-local-settings", LaunchFeedEntryKind.StepCompleted, "Read.", null, true));

        // Assert: every line went through the marshaller rather than straight onto the surface.
        Assert.AreEqual(2, marshalled.Count, "a line was applied without being handed to the surface's thread");
        Assert.AreEqual("Reading this computer's saved settings", viewModel.CurrentStep);
    }

    [TestMethod]
    public void ViewModel_SplashViewModelTests_PictureCopyFailure_IsStatedAsTheCauseWithoutHoldingTheSurface()
    {
        // Arrange: the pictures could not be refreshed, which is a best-effort step's failure.
        var feed = new LaunchActivityFeed();
        feed.Append(Line("picture-cache", LaunchFeedEntryKind.StepFailed, "The picture share could not be read.", "the picture share", false));

        // Act
        var viewModel = new SplashViewModel(new LaunchStepCatalog(), feed);

        // Assert: the failure is still the stated cause, and the surface has no hold to clear.
        Assert.AreEqual("The picture share could not be read.", viewModel.Diagnosis);
    }

    /// <summary>One feed line, the way the runner writes it.</summary>
    private static LaunchFeedEntry Line(
        string stepId,
        LaunchFeedEntryKind kind,
        string text,
        string? target,
        bool? succeeded)
        => new(DateTimeOffset.UtcNow, stepId, kind, text, target, succeeded);
}
