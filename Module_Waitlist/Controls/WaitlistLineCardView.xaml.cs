using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Waitlist.Converters;
using MTM_Waitlist.Module_Waitlist.Helpers;
using MTM_Waitlist.Module_Waitlist.Models;
using MTM_Waitlist.Module_Waitlist.ViewModels;

using MTM_Waitlist.Services;

using System.ComponentModel;

namespace MTM_Waitlist.Module_Waitlist.Controls;

/// <summary>
/// One waitlist row: the four zones of the card, fed by the row it is handed and by nothing else.
/// </summary>
/// <remarks>
/// <para>
/// The card draws what its <see cref="SampleOrder"/> carries and decides no business rule of its own. The one
/// thing it must work out for itself is the colour of the status column, because a brush cannot be bound from
/// an enum: the column's theme is read from the row and handed to the same palette every other status surface
/// uses, so the card and the rest of the application can never disagree about what a state looks like
/// (FR-019).
/// </para>
/// </remarks>
public partial class WaitlistLineCardView : UserControl
{
    /// <summary>
    /// What the card works out about the row it is showing. The control keeps the bindings and the wiring; the
    /// decisions are the view model's (DEV-004, FR-014).
    /// </summary>
    public WaitlistLineCardViewModel ViewModel { get; } = new();

    public static readonly DependencyProperty OrderProperty = DependencyProperty.Register(
        nameof(Order),
        typeof(SampleOrder),
        typeof(WaitlistLineCardView),
        new PropertyMetadata(null, OnOrderChanged));

    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush),
        typeof(Brush),
        typeof(WaitlistLineCardView),
        new PropertyMetadata(null));

    public static readonly DependencyProperty AccentSurfaceBrushProperty = DependencyProperty.Register(
        nameof(AccentSurfaceBrush),
        typeof(Brush),
        typeof(WaitlistLineCardView),
        new PropertyMetadata(null));

    /// <summary>The status column's brush: the one colour the status word and the time ring are drawn in.</summary>
    public static readonly DependencyProperty StatusColumnBrushProperty = DependencyProperty.Register(
        nameof(StatusColumnBrush),
        typeof(Brush),
        typeof(WaitlistLineCardView),
        new PropertyMetadata(null));

    /// <summary>Whether the row carries a status word at all; a row with none draws no word (FR-018).</summary>
    public static readonly DependencyProperty HasStatusWordProperty = DependencyProperty.Register(
        nameof(HasStatusWord),
        typeof(bool),
        typeof(WaitlistLineCardView),
        new PropertyMetadata(true));

    /// <summary>Whether the row names a requesting work centre; a row that names none draws no gap (FR-006).</summary>
    public static readonly DependencyProperty HasRequestingWorkCenterProperty = DependencyProperty.Register(
        nameof(HasRequestingWorkCenter),
        typeof(bool),
        typeof(WaitlistLineCardView),
        new PropertyMetadata(true));

    /// <summary>Whether the row's identifier resolved; an unresolvable value is hidden (FR-101).</summary>
    public static readonly DependencyProperty HasIdentifierProperty = DependencyProperty.Register(
        nameof(HasIdentifier),
        typeof(bool),
        typeof(WaitlistLineCardView),
        new PropertyMetadata(true));

    /// <summary>The ring's accessible name, which states which of the two things it measures (FR-016).</summary>
    public static readonly DependencyProperty RingAccessibleNameProperty = DependencyProperty.Register(
        nameof(RingAccessibleName),
        typeof(string),
        typeof(WaitlistLineCardView),
        new PropertyMetadata(string.Empty));

    private SampleOrder? _subscribedOrder;

    /// <summary>Whether the identifier is drawn as a link to the part's stock window (Deliver Component only).</summary>
    public static readonly DependencyProperty HasStockLinkProperty = DependencyProperty.Register(
        nameof(HasStockLink),
        typeof(bool),
        typeof(WaitlistLineCardView),
        new PropertyMetadata(false));

    public WaitlistLineCardView()
    {
        InitializeComponent();

        // The view model reports a condition the moment it accepts one as one of the four; the card closes the
        // flyout and hands the row and the condition to its host unchanged (FR-070, FR-074, FR-076).
        ViewModel.ConditionAccepted += (_, selection) =>
        {
            StatusConditionFlyout.Hide();
            StatusConditionChosen?.Invoke(this, selection);
        };

        // The time-derived texts are recomputed once a minute while the row is on screen, so the ring and the
        // text inside it must follow the same tick. Re-subscribing on Loaded keeps that working when the list
        // recycles this container.
        Loaded += OnCardLoaded;
        Unloaded += OnCardUnloaded;

        // The status column's colours have one value per surface, so a card already on screen has to re-resolve
        // them when the background theme changes under it rather than keeping the pair it was built with.
        ActualThemeChanged += OnActualThemeChanged;

        ApplyOrderState();
    }

    public SampleOrder? Order
    {
        get => (SampleOrder?)GetValue(OrderProperty);
        set => SetValue(OrderProperty, value);
    }

    public Brush? AccentBrush
    {
        get => (Brush?)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    public Brush? AccentSurfaceBrush
    {
        get => (Brush?)GetValue(AccentSurfaceBrushProperty);
        set => SetValue(AccentSurfaceBrushProperty, value);
    }

    /// <summary>The colour the whole status column is drawn in: the word and the ring (FR-019).</summary>
    public Brush? StatusColumnBrush
    {
        get => (Brush?)GetValue(StatusColumnBrushProperty);
        set => SetValue(StatusColumnBrushProperty, value);
    }

    public bool HasStatusWord
    {
        get => (bool)GetValue(HasStatusWordProperty);
        set => SetValue(HasStatusWordProperty, value);
    }

    public bool HasRequestingWorkCenter
    {
        get => (bool)GetValue(HasRequestingWorkCenterProperty);
        set => SetValue(HasRequestingWorkCenterProperty, value);
    }

    public bool HasIdentifier
    {
        get => (bool)GetValue(HasIdentifierProperty);
        set => SetValue(HasIdentifierProperty, value);
    }

    public bool HasStockLink
    {
        get => (bool)GetValue(HasStockLinkProperty);
        set => SetValue(HasStockLinkProperty, value);
    }

    public string RingAccessibleName
    {
        get => (string)GetValue(RingAccessibleNameProperty);
        set => SetValue(RingAccessibleNameProperty, value);
    }

    /// <summary>The `Open details` tooltip and accessible name, from the resource file rather than a literal (FR-104).</summary>
    public string OpenDetailsText => "Waitlist_Card_OpenDetails.Text".GetLocalized();

    /// <summary>
    /// The announcement that the status word is operable for this row's handler, from the resource file rather
    /// than a literal, so whether the word can be used is announced rather than left to be discovered (FR-075, FR-104).
    /// </summary>
    public string StatusWordHelpText => "Waitlist_Card_StatusWord.SetCondition".GetLocalized();

    /// <summary>
    /// The four conditions the status word's flyout offers, in their settled order. The flyout host carries
    /// them; the flyout's own body and behaviour belong to the status flyout control (FR-071).
    /// </summary>
    public IReadOnlyList<string> ConditionOptions => HandlerStatusCatalog.Conditions;

    private void OnCardLoaded(object sender, RoutedEventArgs e) => ShowOrder(Order);

    private void OnCardUnloaded(object sender, RoutedEventArgs e) => ShowOrder(null);

    /// <summary>
    /// The condition the row's own material handler chose from the status word's flyout, handed on with the row
    /// it belongs to. The card writes nothing itself: the choice is the row's command to run (FR-070, FR-072).
    /// </summary>
    public event EventHandler<(SampleOrder Row, string Condition)>? StatusConditionChosen;

    /// <summary>
    /// Places focus on the flyout's first choice as it opens, so the picker is usable without a pointer (FR-075).
    /// </summary>
    private void OnStatusConditionFlyoutOpened(object? sender, object e) => StatusConditionPicker.FocusFirstChoice();

    /// <summary>
    /// Closes the flyout on the choice (FR-074) and hands the row with the chosen condition to the list, which
    /// invokes the one command that stores it (FR-070, FR-076).
    /// </summary>
    private void OnStatusConditionChosen(object? sender, string condition) => ViewModel.AcceptCondition(condition);

    private async void OnPartLinkClick(object sender, RoutedEventArgs e) =>
        await ViewModel.ShowPartStockAsync(part => PartStockWindow.ShowAsync(App.MainWindow, part));

    private void OnOpenDetailsClick(object sender, RoutedEventArgs e) => ViewModel.OpenDetails(App.GetService<INavigationService>());

    private static void OnOrderChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args) =>
        (dependencyObject as WaitlistLineCardView)?.ShowOrder(args.NewValue as SampleOrder);

    /// <summary>
    /// Takes the row's changes and brings everything the card works out for itself in step with it.
    /// </summary>
    /// <remarks>
    /// The previous row is let go before the new one is taken, so a recycled container never repaints a row it no
    /// longer shows, and one method serves the change callback, the load and the unload alike.
    /// </remarks>
    /// <param name="order">The row the card now holds, or null when it holds none.</param>
    private void ShowOrder(SampleOrder? order)
    {
        _subscribedOrder?.PropertyChanged -= OnOrderPropertyChanged;
        order?.PropertyChanged += OnOrderPropertyChanged;
        _subscribedOrder = order;

        ApplyOrderState();
    }

    /// <summary>
    /// Any change to the row redraws the card, which is what keeps a recycled container truthful about the row it
    /// now holds. Every value the card derives is recomputed, so a change to one field cannot leave another stale.
    /// </summary>
    private void OnOrderPropertyChanged(object? sender, PropertyChangedEventArgs e) => ApplyOrderState();

    /// <summary>
    /// Brings everything the card works out for itself in step with the row it now holds.
    /// </summary>
    private void ApplyOrderState()
    {
        ViewModel.Attach(Order);

        HasStatusWord = ViewModel.HasStatusWord;
        HasRequestingWorkCenter = ViewModel.HasRequestingWorkCenter;
        HasStockLink = ViewModel.HasStockLink;
        HasIdentifier = ViewModel.HasIdentifier;

        UpdateRingAccessibleName();
        UpdateStatusColumnBrush();
    }

    /// <summary>
    /// States which of the two things the ring measures, so a screen reader reads the same thing the ring is
    /// drawing: the time the request has left while it is live, the time it took once it has closed (FR-015,
    /// FR-016).
    /// </summary>
    private void UpdateRingAccessibleName() => RingAccessibleName = ViewModel.RingAccessibleName;

    /// <summary>
    /// Repaints the status column when the surface under the card changes.
    /// </summary>
    private void OnActualThemeChanged(FrameworkElement sender, object args) => UpdateStatusColumnBrush();

    /// <summary>
    /// Paints the status column from the view model's palette reading, asked for the surface the card is actually
    /// on (FR-019).
    /// </summary>
    private void UpdateStatusColumnBrush() =>
        StatusColumnBrush = ViewModel.StatusColumnBrushFor(ActualTheme == ElementTheme.Dark);
}
