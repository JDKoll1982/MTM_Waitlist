using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.UI.Xaml;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.GenericRequest.ViewModels;

/// <summary>
/// The item step: pick the item the request is about, and answer the one question that item's own configuration
/// declares.
/// </summary>
/// <remarks>
/// The question is asked here rather than on a later step because the work-order flow asks the same question in the
/// same place, so one item is answered identically whichever flow raised it (FR-006, FR-007, research R4). An item
/// whose configuration cannot be read never reaches this screen: the seam reports the step unavailable instead, so
/// no item is offered without the question it was supposed to ask (FR-021).
/// </remarks>
public sealed partial class GenericRequestItemViewModel : GenericRequestStepViewModel
{
    /// <summary>The plant systems a part can be looked up in, in the order their cards are drawn.</summary>
    private static readonly GenericRequestPartSystem[] s_partSystems =
    [
        GenericRequestPartSystem.Visual,
        GenericRequestPartSystem.Wip,
    ];

    private readonly IGenericRequestStepData _data;

    public GenericRequestItemViewModel(IGenericRequestStepData data, IGenericRequestNavigator navigator)
        : base(navigator)
    {
        ArgumentNullException.ThrowIfNull(data);

        _data = data;
    }

    public override GenericRequestStep Step => GenericRequestStep.Item;

    public override string TitleKey => "GenericRequest_Item_Title.Text";

    public override string IntroKey => "GenericRequest_Item_Intro.Text";

    public override string EmptyKey => "GenericRequest_Item_Empty.Text";

    public ObservableCollection<GenericRequestItemOption> Options { get; } = new();

    /// <summary>The options the chosen item's enumerated question offers.</summary>
    public ObservableCollection<string> AnswerOptions { get; } = new();

    [ObservableProperty]
    public partial GenericRequestItemOption? Selected { get; set; }

    /// <summary>
    /// The requester's answer to the chosen item's question. One field for both kinds of question, because a text
    /// answer and a chosen option are the same thing to the draft and to the store.
    /// </summary>
    [ObservableProperty]
    public partial string Answer { get; set; } = string.Empty;

    /// <summary>The question the chosen item asks, or empty when it asks nothing.</summary>
    public string PromptText => Selected?.PromptText ?? string.Empty;

    /// <summary>Whether the chosen item asks anything at all.</summary>
    public bool HasQuestion => Selected?.AnswerKind is GenericRequestAnswerKind.Text or GenericRequestAnswerKind.Choice;

    /// <summary>Whether the question takes free text.</summary>
    public bool IsTextAnswer => Selected?.AnswerKind == GenericRequestAnswerKind.Text;

    /// <summary>Whether the question takes one of a fixed set of options.</summary>
    public bool IsChoiceAnswer => Selected?.AnswerKind == GenericRequestAnswerKind.Choice;

    /// <summary>Whether the answer given is incomplete, so the step can say why it will not move on.</summary>
    public bool IsAnswerIncomplete => HasQuestion && !IsAnswerComplete;

    /// <summary>Whether the question block is drawn at all.</summary>
    public Visibility QuestionVisibility => HasQuestion ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether the free-text box is drawn.</summary>
    public Visibility TextAnswerVisibility => IsTextAnswer ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether the option list is drawn.</summary>
    public Visibility ChoiceAnswerVisibility => IsChoiceAnswer ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether the note saying the answer is incomplete is drawn.</summary>
    public Visibility IncompleteVisibility => IsAnswerIncomplete ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The longest answer the question accepts, or 0 when it sets no ceiling.</summary>
    public int MaxAnswerLength => Selected?.MaxLength ?? 0;

    /// <summary>The note shown while the question is unanswered, worded for the person answering it.</summary>
    public string AnswerIncompleteText => "GenericRequest_Item_Answer_Incomplete.Text".GetLocalized();

    /// <summary>
    /// A question that does not apply is answered, so the step can be left. A card that names no item of its own can
    /// only be left once the thing behind it has named one: the finished-product cards once the page behind them has
    /// named the kind, and the inventoried-goods cards once the part step has stated the number that decides which
    /// item the request is.
    /// </summary>
    protected override bool CanAnswer =>
        Selected switch
        {
            { IsFinishedProductGroup: true } => RequestItemCatalog.IsFinishedProductPickup(Draft.ItemCode),
            { IsInventoriedGoodsGroup: true } => true,
            null => false,
            _ => IsAnswerComplete,
        };

    private bool IsAnswerComplete
    {
        get
        {
            if (Selected is not { } selected)
            {
                return false;
            }

            return selected.AnswerKind switch
            {
                GenericRequestAnswerKind.None => true,
                GenericRequestAnswerKind.Choice => !string.IsNullOrWhiteSpace(Answer),
                _ => IsTextAnswerWithinLimits(selected),
            };
        }
    }

    /// <summary>
    /// Show the page that asks which kind of finished product this request is picking up.
    /// </summary>
    /// <remarks>
    /// The four finished-product pickups are one card here, because a person collecting the product is not choosing
    /// between finished goods, non-conforming stock, work in process and outside service by name — they know which
    /// one it is, and the page behind the card asks them. Clicking the card never selects it, so the item is only
    /// ever named by that page (FR-007).
    /// </remarks>
    [RelayCommand]
    private void OpenFinishedProductChooser() => Navigator.ShowFinishedProductChooser();

    /// <summary>
    /// Show the finished-product chooser when the card that was clicked is one of the finished-product cards.
    /// </summary>
    /// <remarks>
    /// Choosing any other card is the grid's own selection, so a click on one is not this step's to act on.
    /// </remarks>
    /// <param name="item">The item the grid reported as clicked.</param>
    public void OpenFinishedProductChooserFor(object? item)
    {
        if (item is GenericRequestItemOption { IsFinishedProductGroup: true })
        {
            OpenFinishedProductChooser();
        }
    }

    /// <summary>
    /// Move on when the card the requester double-tapped is the one already chosen.
    /// </summary>
    /// <remarks>
    /// A double tap is a shortcut for choosing a card and pressing Continue, so it is refused wherever Continue is:
    /// a card that names no item of its own still needs the page behind it, and a question left unanswered still needs
    /// its answer. A double tap on a card that is not the chosen one chooses nothing, because the first tap has not
    /// moved the choice yet.
    /// </remarks>
    /// <param name="item">The card the grid reported as double-tapped.</param>
    public void AdvanceFromDoubleTap(object? item)
    {
        if (item is GenericRequestItemOption option
            && ReferenceEquals(option, Selected)
            && ContinueCommand.CanExecute(null))
        {
            ContinueCommand.Execute(null);
        }
    }

    protected override async Task LoadCoreAsync()
    {
        var result = await _data.ReadItemsAsync(Draft.Category);

        Options.Clear();
        var finishedProductCardsAdded = false;
        var inventoriedGoodsCardsAdded = false;

        foreach (var option in result.Items)
        {
            if (RequestItemCatalog.IsFinishedProductPickup(option.Code))
            {
                // The four pickups are one card per plant system, and the rest are folded into it, so the card keeps
                // the place in the list the catalog gave that family.
                if (!finishedProductCardsAdded)
                {
                    finishedProductCardsAdded = true;
                    AddFinishedProductCards();
                }

                continue;
            }

            if (GenericRequestPartKind.IsInventoriedItem(option.Code))
            {
                // The material items are one card per plant system as well: the requester knows the number they are
                // collecting, and the number decides which of these items the request becomes.
                if (!inventoriedGoodsCardsAdded)
                {
                    inventoriedGoodsCardsAdded = true;
                    AddInventoriedGoodsCards();
                }

                continue;
            }

            Options.Add(option);
        }

        // The card is matched on what the draft says the request is, not on a code the card carries: a card that
        // names no item of its own is found again by the item behind it and, when the draft recorded one, the system
        // it was looked up in. A draft written before the system was recorded reads as the first of the pair rather
        // than as no card at all.
        Selected = Options.FirstOrDefault(option => string.Equals(option.Code, Draft.ItemCode, StringComparison.OrdinalIgnoreCase))
            ?? Options.FirstOrDefault(option =>
                option.IsInventoriedGoodsGroup
                && GenericRequestPartKind.IsInventoriedItem(Draft.ItemCode)
                && (Draft.PartSystem is null || option.PartSystem == Draft.PartSystem))
            ?? Options.FirstOrDefault(option =>
                option.IsFinishedProductGroup
                && RequestItemCatalog.IsFinishedProductPickup(Draft.ItemCode)
                && (Draft.PartSystem is null || option.PartSystem == Draft.PartSystem));

        if (Selected is not null && string.Equals(Selected.Code, Draft.ItemCode, StringComparison.OrdinalIgnoreCase))
        {
            Answer = Draft.Answer;
        }

        Apply(result);
    }

    /// <summary>
    /// Adds the two finished-product cards, one per plant system, each of which opens the page that asks which kind
    /// of product is being collected.
    /// </summary>
    private void AddFinishedProductCards()
    {
        var name = RequestItemCatalog.ResolveFinishedProductPickupLabel();
        var caption = GenericRequestItemCardText.InventoriedWith;

        foreach (var system in s_partSystems)
        {
            Options.Add(GenericRequestItemOption.FinishedProductGroup(
                name,
                system,
                caption,
                GenericRequestPartSystemNames.CardNameOf(system)));
        }
    }

    /// <summary>
    /// Adds the two inventoried-goods cards, one per plant system, each of which replaces that category's per-material
    /// items: the part number stated on the next step decides whether the request is about a coil, a flatstock or a
    /// component.
    /// </summary>
    private void AddInventoriedGoodsCards()
    {
        var name = GenericRequestItemCardText.InventoriedGoods;
        var caption = GenericRequestItemCardText.InventoriedWith;

        foreach (var system in s_partSystems)
        {
            Options.Add(GenericRequestItemOption.InventoriedGoods(
                name,
                system,
                caption,
                GenericRequestPartSystemNames.CardNameOf(system)));
        }
    }

    protected override void CommitToDraft()
    {
        if (Selected is not { } selected)
        {
            return;
        }

        // A card that names no item of its own records where the part is looked up and nothing else. The
        // finished-product card's item was already named by the page behind it, and the inventoried-goods card's item
        // is named by the part step once the number says what kind of part it is.
        if (selected.IsGroup)
        {
            RecordPartSystem(selected.PartSystem);

            if (selected.IsInventoriedGoodsGroup)
            {
                Draft.ItemName = selected.Name;
                Draft.RequiresPart = true;
                Draft.RequiresDunnage = false;
                Draft.RequiresScrap = false;
                Draft.RequiresDie = false;
                Draft.Answer = string.Empty;
                Draft.EstimatedMinutes = null;
            }

            return;
        }

        RecordPartSystem(selected.PartSystem);

        Draft.ItemCode = selected.Code;
        Draft.ItemName = selected.Name;
        Draft.RequiresPart = selected.NeedsPart;
        Draft.RequiresDunnage = selected.NeedsDunnage;
        Draft.RequiresScrap = selected.NeedsScrap;
        Draft.RequiresDie = selected.NeedsDie;
        Draft.Answer = Answer.Trim();
        Draft.EstimatedMinutes = selected.AllottedMinutes;
    }

    /// <summary>
    /// Records which plant system the part is looked up in, and forgets a part that was looked up in the other one.
    /// </summary>
    /// <remarks>
    /// A number proved in one system is not a number proved in the other, so a card that changes the system clears the
    /// stated part, the sequence and the reading it produced rather than carrying them across.
    /// </remarks>
    private void RecordPartSystem(GenericRequestPartSystem? system)
    {
        if (Draft.PartSystem == system)
        {
            return;
        }

        var hadPart = Draft.PartNumber.Length > 0 || Draft.ItemCode.Length > 0;

        Draft.PartSystem = system;

        if (hadPart)
        {
            Draft.PartNumber = string.Empty;
            Draft.PartType = RequestPartType.Unknown;
            Draft.Sequence = string.Empty;
            Draft.SequenceSource = string.Empty;
            Draft.QuantityReading = null;
        }
    }

    partial void OnSelectedChanged(GenericRequestItemOption? value)
    {
        // The cards draw their own outline and check, so the cards themselves say which one is chosen rather than the
        // grid's selection, which is lost when the step reloads.
        foreach (var option in Options)
        {
            option.IsSelected = ReferenceEquals(option, value);
        }

        AnswerOptions.Clear();
        foreach (var option in value?.AnswerOptions ?? Array.Empty<string>())
        {
            AnswerOptions.Add(option);
        }

        // A different item asks a different question, so an answer given for the previous item is not an answer to
        // this one and is cleared rather than carried across. The fill goes with it, because every answer it
        // supplied was a statement about the item the request no longer carries (FR-009). Only a *changed* item
        // counts: the first item a request ever picks has nothing before it to carry anything over from, and a card
        // that names no item at all changes nothing the step holds.
        if (value?.IsGroup != true
            && !string.Equals(value?.Code, Draft.ItemCode, StringComparison.OrdinalIgnoreCase))
        {
            Answer = string.Empty;

            if (Draft.ItemCode.Length > 0)
            {
                Draft.JobFill = null;
            }
        }

        OnPropertyChanged(nameof(PromptText));
        OnPropertyChanged(nameof(HasQuestion));
        OnPropertyChanged(nameof(IsTextAnswer));
        OnPropertyChanged(nameof(IsChoiceAnswer));
        OnPropertyChanged(nameof(IsAnswerIncomplete));
        OnPropertyChanged(nameof(QuestionVisibility));
        OnPropertyChanged(nameof(TextAnswerVisibility));
        OnPropertyChanged(nameof(ChoiceAnswerVisibility));
        OnPropertyChanged(nameof(IncompleteVisibility));
        OnPropertyChanged(nameof(MaxAnswerLength));
        NotifyAnswerChanged();
    }

    partial void OnAnswerChanged(string value)
    {
        OnPropertyChanged(nameof(IsAnswerIncomplete));
        OnPropertyChanged(nameof(IncompleteVisibility));
        NotifyAnswerChanged();
    }

    private bool IsTextAnswerWithinLimits(GenericRequestItemOption selected)
    {
        var trimmed = Answer.Trim();
        var minimum = Math.Max(0, selected.MinLength);

        return trimmed.Length >= minimum
            && (selected.MaxLength <= 0 || trimmed.Length <= selected.MaxLength);
    }
}
