using Microsoft.UI.Xaml.Media;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Waitlist.Converters;
using MTM_Waitlist.Module_Waitlist.Helpers;
using MTM_Waitlist.Module_Waitlist.Models;

namespace MTM_Waitlist.Module_Waitlist.ViewModels;

/// <summary>
/// What one waitlist card works out about the row it is showing: which of the row's facts it can draw, what its
/// time ring is measuring, and the colour of its status column.
/// </summary>
/// <remarks>
/// <para>
/// The card draws what its <see cref="SampleOrder"/> carries and decides no business rule of its own; the
/// decisions it does make live here, where a test can reach them, and the control keeps the bindings and the
/// event wiring (DEV-004, FR-014).
/// </para>
/// <para>
/// <b>The status column's colour is one of the decisions.</b> A brush cannot be bound from an enum, so the column's
/// theme is read from the row and handed to the same palette every other status surface uses, which is what keeps
/// the card and the rest of the application from disagreeing about what a state looks like (FR-019).
/// </para>
/// </remarks>
public sealed class WaitlistLineCardViewModel
{
    /// <summary>
    /// The one status palette converter; it holds no state, so one instance serves every card.
    /// </summary>
    private readonly RequestStatusToBrushConverter _statusToBrush = new();

    private SampleOrder? _order;

    /// <summary>The row the card is drawing.</summary>
    public SampleOrder? Order => _order;

    /// <summary>Whether the row carries a status word at all; a row with none draws no word (FR-018).</summary>
    public bool HasStatusWord => !string.IsNullOrWhiteSpace(_order?.StatusWord);

    /// <summary>Whether the row names a requesting work centre; a row that names none draws no gap (FR-006).</summary>
    public bool HasRequestingWorkCenter => !string.IsNullOrWhiteSpace(_order?.RequestedPressName);

    /// <summary>Whether the identifier is drawn as a link to the part's stock window (Deliver Component only).</summary>
    public bool HasStockLink =>
        !string.IsNullOrWhiteSpace(_order?.StockLookupPartNumber) && !string.IsNullOrWhiteSpace(_order?.Subtitle);

    /// <summary>Whether the row's identifier resolved; an unresolvable value is hidden (FR-101).</summary>
    public bool HasIdentifier => !string.IsNullOrWhiteSpace(_order?.Subtitle) && !HasStockLink;

    /// <summary>
    /// States which of the two things the ring measures, so a screen reader reads the same thing the ring is
    /// drawing: the time the request has left while it is live, the time it took once it has closed (FR-015,
    /// FR-016).
    /// </summary>
    public string RingAccessibleName =>
        (_order?.RingMeasure ?? TimeRingMeasure.TimeLeft) == TimeRingMeasure.TimeTaken
            ? "Waitlist_Card_Ring.TimeTaken".GetLocalized()
            : "Waitlist_Card_Ring.TimeLeft".GetLocalized();

    /// <summary>Takes the row the card now holds.</summary>
    /// <param name="order">The row, or null when the card is empty.</param>
    public void Attach(SampleOrder? order) => _order = order;

    /// <summary>
    /// Paints the status column from the row's own theme and the surface the card is actually on, through the one
    /// status palette (FR-019).
    /// </summary>
    /// <remarks>
    /// The surface is handed in rather than read from the application, because the background theme is chosen per
    /// person and applied to the shell's element, so the two can differ. The palette answers a pair of colours for
    /// each of the three themes — one for a light card and one for a dark one — so the word and the ring stay
    /// legible on either.
    /// </remarks>
    /// <param name="isDarkSurface">Whether the card is drawn on a dark surface.</param>
    /// <returns>The brush the status column, the status word and the ring are drawn in.</returns>
    public Brush? StatusColumnBrushFor(bool isDarkSurface) =>
        _statusToBrush.Convert(
            _order?.StatusTheme ?? StatusColumnTheme.Normal,
            typeof(Brush),
            isDarkSurface
                ? RequestStatusToBrushConverter.StatusColumnThemeOnDarkParameter
                : RequestStatusToBrushConverter.StatusColumnThemeParameter,
            string.Empty) as Brush
        ?? RequestStatusPalette.BackgroundBrushFor(_order?.Status);

    /// <summary>
    /// Takes the condition a handler chose from the status word's flyout, when the row is on screen and the choice
    /// is one of the four.
    /// </summary>
    /// <remarks>
    /// The vocabulary is closed at both ends, so a host cannot be handed a value the store would refuse (FR-071,
    /// FR-102). Writing it is the row's own command, which the card raises rather than invokes (FR-070, FR-076).
    /// </remarks>
    /// <param name="condition">The condition the flyout reported.</param>
    /// <param name="chosen">The row and the condition to hand on, when the choice is one of the four.</param>
    /// <returns>True when there is a choice to hand on.</returns>
    public bool TryAcceptCondition(string? condition, out (SampleOrder Row, string Condition) chosen)
    {
        chosen = default;

        if (_order is not { } row || condition is null || !HandlerStatusCatalog.IsCondition(condition))
        {
            return false;
        }

        chosen = (row, condition);
        return true;
    }

    /// <summary>
    /// Takes the condition a handler chose and reports it, when it is one of the four. The control hands it on.
    /// </summary>
    /// <param name="condition">The condition the flyout reported.</param>
    public void AcceptCondition(string? condition)
    {
        if (TryAcceptCondition(condition, out var chosen))
        {
            ConditionAccepted?.Invoke(this, chosen);
        }
    }

    /// <summary>
    /// The row and the condition a handler chose, for the control to hand to its host unchanged.
    /// </summary>
    public event EventHandler<(SampleOrder Row, string Condition)>? ConditionAccepted;

    /// <summary>
    /// Opens the part's stock window for the row on screen, when it names a part to look up.
    /// </summary>
    /// <param name="show">Shows the stock window for one part number.</param>
    /// <returns>A task that completes when the window has closed.</returns>
    public async Task ShowPartStockAsync(Func<string, Task> show)
    {
        if (_order?.StockLookupPartNumber is not { Length: > 0 } part)
        {
            return;
        }

        await show(part).ConfigureAwait(true);
    }

    /// <summary>
    /// Opens the request the row names, handing the row over first so the list's connected animation still runs.
    /// </summary>
    /// <param name="navigationService">The application's own navigation service.</param>
    public void OpenDetails(INavigationService navigationService)
    {
        if (_order is not { } order)
        {
            return;
        }

        navigationService.SetListDataItemForNextConnectedAnimation(order);
        navigationService.NavigateTo(typeof(WaitlistViewDetailViewModel).FullName!, order.Id);
    }
}
