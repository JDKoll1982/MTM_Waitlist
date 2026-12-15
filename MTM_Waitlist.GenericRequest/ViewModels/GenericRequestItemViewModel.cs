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
    private readonly IGenericRequestStepData _data;

    /// <summary>Whether an answer is being restored from a draft rather than given by the requester.</summary>
    private bool _restoring;

    /// <summary>The card the request is currently raised as, so a different card can be told from the same one.</summary>
    private string _cardCode = string.Empty;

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

    /// <summary>
    /// The option the list has chosen, for a card that asks with a list rather than a box.
    /// </summary>
    /// <remarks>
    /// The list cannot be bound to <see cref="Answer"/> itself. A list that is empty — which is what every text
    /// question draws — reports a null selection the moment its source changes, and a two-way binding would then write
    /// that null back over the answer, deleting what the requester typed as they typed it (owner report,
    /// 2026-12-11). The list therefore has its own property, and choosing an option states the answer through it.
    /// </remarks>
    [ObservableProperty]
    public partial string? SelectedOption { get; set; }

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

    /// <summary>
    /// Whether the step draws its Continue button: only when the chosen card asked a question.
    /// </summary>
    /// <remarks>
    /// A card is clicked and the step leaves, so a Continue beside the cards would be a second control doing what the
    /// click already does. The exception is a card that asks a question: the click cannot leave, because there is no
    /// answer to leave with, so the button appears beside the question and is the way on once the answer is given.
    /// </remarks>
    public bool ShowsContinue => HasQuestion;

    /// <summary>The longest answer the question accepts, or 0 when it sets no ceiling.</summary>
    public int MaxAnswerLength => Selected?.MaxLength ?? 0;

    /// <summary>The note shown while the question is unanswered, worded for the person answering it.</summary>
    public string AnswerIncompleteText => "GenericRequest_Item_Answer_Incomplete.Text".GetLocalized();

    /// <summary>
    /// A question that does not apply is answered, so the step can be left. A shape card that asks nothing is
    /// answered the moment it is chosen: the page behind it asks what it needs, so nothing is left unanswered here.
    /// </summary>
    protected override bool CanAnswer =>
        Selected switch
        {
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
    /// Choose the card the requester clicked and, where the step may move on, leave it.
    /// </summary>
    /// <remarks>
    /// The card is the choice and the way on, the way it is on the category step: one click marks the card and leaves,
    /// rather than a click to choose and a second click or Continue to proceed. Continue stays bound and enabled, so a
    /// person who arrives by keyboard has the same way forward.
    /// <para>
    /// A card that asks a question does not leave on the click that chooses it, because there is nothing to leave
    /// with: <see cref="CanAnswer"/> is what refuses, exactly as it refuses Continue, so the question appears, the
    /// requester answers it, and then the step moves. A card that names no item of its own — the inventoried-goods
    /// cards, whose item the part step decides — is answered by being reachable, so its click is the way to that page.
    /// </para>
    /// </remarks>
    /// <param name="item">The card the grid reported as clicked.</param>
    public void SelectFromItem(object? item)
    {
        if (item is not GenericRequestItemOption option)
        {
            return;
        }

        Selected = option;

        if (ContinueCommand.CanExecute(null))
        {
            ContinueCommand.Execute(null);
        }
    }

    protected override async Task LoadCoreAsync()
    {
        var result = await _data.ReadItemsAsync(Draft.Category);

        Options.Clear();

        foreach (var card in GenericRequestItemShapes.CardsFor(
            Draft.Category,
            result.Items,
            Draft.PartSystem ?? GenericRequestPartSystem.Visual))
        {
            Options.Add(card);
        }

        _restoring = true;

        Selected = MatchCard();
        _cardCode = Selected?.Code ?? string.Empty;

        if (Selected is { } selected && AnswerForCard(selected) is { } answer)
        {
            Answer = answer;
        }

        _restoring = false;

        Apply(result);
    }

    /// <summary>
    /// The card that owns what the draft already says, so a request resumed from a draft opens on the question it was
    /// raised with.
    /// </summary>
    /// <remarks>
    /// The match is by shape rather than by the card's own code, because a card's code names a question while the
    /// draft holds a stored item code. A draft written before the collapse therefore still finds its card: it holds
    /// one of the twenty-one codes, and the shape that produces that code is the card to select.
    /// </remarks>
    private GenericRequestItemOption? MatchCard()
    {
        if (string.IsNullOrWhiteSpace(Draft.ItemCode))
        {
            return null;
        }

        foreach (var option in Options)
        {
            if (option.Shape is not { } shape
                || GenericRequestItemShapes.Find(Draft.Category, shape) is not { } definition)
            {
                continue;
            }

            if (definition.Produces.Any(code => string.Equals(code, Draft.ItemCode, StringComparison.OrdinalIgnoreCase)))
            {
                return option;
            }
        }

        // A product is named by the part step, so a draft holding one of the four product codes belongs to the Part
        // card: no shape produces them, and the card that derives them is the one the part step sits behind.
        return GenericRequestItemShapes.PartDerivedCodes.Contains(Draft.ItemCode, StringComparer.OrdinalIgnoreCase)
            ? Options.FirstOrDefault(option => option.Shape == GenericRequestItemShape.Part)
            : null;
    }

    /// <summary>
    /// The answer the draft recorded, when the card that owns it is the one asking a question on this step: the
    /// thing the draft names, or the description an <c>Other</c> request carries.
    /// </summary>
    private string? AnswerForCard(GenericRequestItemOption selected)
    {
        if (!selected.RequiresAnswer)
        {
            return null;
        }

        if (selected.Shape != GenericRequestItemShape.Thing)
        {
            return Draft.Answer.Length == 0 ? null : Draft.Answer;
        }

        // The thing card's answer is the name of the thing the draft recorded, so it is rebuilt from the draft rather
        // than echoed: a fixed thing is named by its own code, and a product by the fact that the part step is the one
        // that names it.
        var choices = GenericRequestItemShapes.ThingChoices(Draft.Category);
        var choice = choices.FirstOrDefault(
                candidate => string.Equals(candidate.ItemCode, Draft.ItemCode, StringComparison.OrdinalIgnoreCase))
            ?? (Draft.RequiresPart ? choices.FirstOrDefault(candidate => candidate.AsksProductKind) : null);

        return choice is null ? null : GenericRequestItemCardText.ThingChoiceLabel(choice);
    }

    protected override void CommitToDraft()
    {
        if (Selected is not { Shape: { } shape } selected)
        {
            return;
        }

        RecordPartSystem(selected.PartSystem);

        _cardCode = selected.Code;

        Draft.ItemName = selected.Name;
        Draft.RequiresPart = selected.NeedsPart;
        Draft.RequiresDunnage = selected.NeedsDunnage;
        Draft.RequiresScrap = selected.NeedsScrap;
        Draft.RequiresDie = selected.NeedsDie;
        Draft.Answer = selected.RequiresAnswer ? (Answer ?? string.Empty).Trim() : string.Empty;
        Draft.EstimatedMinutes = selected.AllottedMinutes;

        // The item code is stated only where the card itself names it: a fixed thing, or a card that stands for a
        // single stored row such as the description. A card that produces several codes keeps the one the draft
        // already holds, because re-picking the same card is not a statement that the request is now something else —
        // it is only ever cleared when the chosen card does not own it.
        var code = shape == GenericRequestItemShape.Thing ? ThingCode(selected) : SingleCodeFor(shape);
        Draft.ItemCode = code.Length > 0 || !ShapeOwnsCurrentCode(shape) ? code : Draft.ItemCode;

        if (shape == GenericRequestItemShape.Thing)
        {
            Draft.RequiresPart = ThingAsksForPart(selected);
        }
    }

    /// <summary>Whether the chosen card's shape produces the item code the draft already holds.</summary>
    private bool ShapeOwnsCurrentCode(GenericRequestItemShape shape) =>
        (shape == GenericRequestItemShape.Part
            && GenericRequestItemShapes.PartDerivedCodes.Contains(Draft.ItemCode, StringComparer.OrdinalIgnoreCase))
        || (GenericRequestItemShapes.Find(Draft.Category, shape) is { } definition
            && definition.Produces.Any(
                produced => string.Equals(produced, Draft.ItemCode, StringComparison.OrdinalIgnoreCase)));

    /// <summary>The one stored code a shape records, or empty when the page behind the card decides which of several.</summary>
    private string SingleCodeFor(GenericRequestItemShape shape) =>
        GenericRequestItemShapes.Find(Draft.Category, shape) is { Produces.Length: 1 } definition
            ? definition.Produces[0]
            : string.Empty;

    /// <summary>The stored code the thing card's answer records, or empty when the part step derives it.</summary>
    private string ThingCode(GenericRequestItemOption selected) =>
        ThingChoice(selected)?.ItemCode ?? string.Empty;

    /// <summary>Whether the thing card's answer sends the request down the part step's product questions.</summary>
    private bool ThingAsksForPart(GenericRequestItemOption selected) => ThingChoice(selected)?.AsksProductKind == true;

    private GenericRequestThingChoice? ThingChoice(GenericRequestItemOption selected) =>
        GenericRequestItemShapes.ThingChoices(Draft.Category)
            .FirstOrDefault(candidate => string.Equals(
                GenericRequestItemCardText.ThingChoiceLabel(candidate),
                (Answer ?? string.Empty).Trim(),
                StringComparison.OrdinalIgnoreCase));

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
            Draft.PartSource = null;
            Draft.QuantityReading = null;
        }
    }

    partial void OnSelectedChanged(GenericRequestItemOption? value)
    {
        AnswerOptions.Clear();

        // The list is emptied above, so whatever it had chosen belongs to the card that is gone. It is reset here
        // rather than left to the list's own null report, which is deliberately not written back to the answer.
        SelectedOption = null;

        foreach (var option in value?.AnswerOptions ?? Array.Empty<string>())
        {
            AnswerOptions.Add(option);
        }

        // A different card asks a different question, so an answer given for the previous one is not an answer to
        // this one and is cleared rather than carried across. The fill goes with it, because every answer it
        // supplied was a statement about the item the request no longer carries (FR-009). Only a *changed* card
        // counts: the first card a request ever picks has nothing before it to carry anything over from, and a card
        // restored from a draft is not a change the requester made.
        if (!_restoring && !string.Equals(value?.Code, _cardCode, StringComparison.OrdinalIgnoreCase))
        {
            Answer = string.Empty;

            if (Draft.ItemCode.Length > 0 || _cardCode.Length > 0)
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
        OnPropertyChanged(nameof(ShowsContinue));
        OnPropertyChanged(nameof(TextAnswerVisibility));
        OnPropertyChanged(nameof(ChoiceAnswerVisibility));
        OnPropertyChanged(nameof(IncompleteVisibility));
        OnPropertyChanged(nameof(MaxAnswerLength));
        NotifyAnswerChanged();
    }

    /// <summary>
    /// Choosing an option states the answer, because a list choice and a typed answer are the same answer.
    /// </summary>
    /// <remarks>
    /// The list clearing itself — which it does every time its contents change, and which it reports as a null
    /// selection — states nothing and is deliberately not written back. Writing it back is what deleted the text the
    /// requester had typed into the box beside it (owner report, 2026-12-11).
    /// </remarks>
    partial void OnSelectedOptionChanged(string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            Answer = value;
        }
    }

    partial void OnAnswerChanged(string value)
    {
        // The answer normally arrives from the box, but a list that is emptied and refilled can still report a null
        // selection. A null is folded into "no answer" once, here, before anything reads the answer through the
        // properties raised below (owner report, 2026-12-11).
        if (value is null)
        {
            Answer = string.Empty;
            return;
        }

        // An answer can also arrive without the requester touching the list — restored from a draft, or pre-filled by
        // the step — so the list is brought to the same answer, and only a real answer is ever put in front of it. A
        // list that cannot show the value reports null back, which the rule above leaves alone instead of deleting
        // the answer.
        if (IsChoiceAnswer
            && !string.IsNullOrEmpty(value)
            && !string.Equals(SelectedOption, value, StringComparison.Ordinal))
        {
            SelectedOption = value;
        }

        OnPropertyChanged(nameof(IsAnswerIncomplete));
        OnPropertyChanged(nameof(IncompleteVisibility));
        NotifyAnswerChanged();

        // A chosen answer is the answer, so the step leaves on it the way it leaves on a card click: choosing the
        // thing and saying which one is two clicks, not three. An answer restored from a draft is not a choice the
        // requester just made, so it never moves the step.
        if (!_restoring && IsChoiceAnswer && ContinueCommand.CanExecute(null))
        {
            ContinueCommand.Execute(null);
        }
    }

    private bool IsTextAnswerWithinLimits(GenericRequestItemOption selected)
    {
        // The answer is drawn in two controls at once — the free-text box and the option list — and the option list
        // reports a null selected item whenever the question changes or the list is refilled. A null is therefore a
        // real value here, not an impossible one: it is read as no answer at all before its length is measured.
        var trimmed = (Answer ?? string.Empty).Trim();
        var minimum = Math.Max(0, selected.MinLength);

        return trimmed.Length >= minimum
            && (selected.MaxLength <= 0 || trimmed.Length <= selected.MaxLength);
    }
}
