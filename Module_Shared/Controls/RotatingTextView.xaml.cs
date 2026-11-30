using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

using Windows.Foundation;

namespace MTM_Waitlist.Module_Shared.Controls;

/// <summary>
/// A line of status that rotates: the line on screen slips away and the line replacing it rises into its place.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why a control rather than a <c>TextBlock</c>.</b> A value that is replaced between frames reads as a flicker,
/// and on a launch that is still working a flicker is indistinguishable from a fault. The transition is what makes
/// the surface look like it is still working, which is the whole job of the line it draws.
/// </para>
/// <para>
/// <b>The system's animation setting is obeyed.</b> With animations switched off the value is replaced outright.
/// Movement somebody has asked not to see is not a decoration to keep, and it is also what a person with a
/// vestibular sensitivity needs. The check is the same one the scrolling text control beside this one makes.
/// </para>
/// <para>
/// <b>A rapid succession of values settles on the last one.</b> Work can report faster than the transition runs,
/// so a change arriving mid-transition stops the one in flight and starts again from what is on screen. Without
/// that, a value arriving during the fade-out would be overwritten by the fade-out's own ending.
/// </para>
/// <para>
/// <b>It is announced rather than only drawn.</b> The value is a live region, so a screen reader reads the status
/// as it changes instead of leaving a blind reader with no account of a launch that is taking a while.
/// </para>
/// </remarks>
public sealed partial class RotatingTextView : UserControl
{
    /// <summary>The value shown on the line. Setting it rotates the line to it.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text),
        typeof(string),
        typeof(RotatingTextView),
        new PropertyMetadata(string.Empty, OnTextChanged));

    /// <summary>
    /// How the line is aligned within the control. It is declared here because a <see cref="UserControl"/> carries
    /// the font properties and not this one, so a caller sizing a status line for a centre-aligned surface would
    /// otherwise have nothing to set.
    /// </summary>
    public static readonly DependencyProperty TextAlignmentProperty = DependencyProperty.Register(
        nameof(TextAlignment),
        typeof(TextAlignment),
        typeof(RotatingTextView),
        new PropertyMetadata(TextAlignment.Left));

    /// <summary>The transition itself, which keeps the rotation in flight and decides whether one is played.</summary>
    private readonly RotatingTextTransition _transition = new();

    /// <summary>Creates the control.</summary>
    public RotatingTextView()
    {
        InitializeComponent();

        // A status line is a live region: it changes without anybody asking, so a screen reader is told rather
        // than left to discover it.
        AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);

        // A UserControl is not itself an automation element - the line inside it is - so the caller's automation
        // id is carried down to the element that can actually be found. Without this a driven run has to locate
        // the status by its own text, which changes under it.
        RegisterPropertyChangedCallback(AutomationProperties.AutomationIdProperty, OnAutomationIdChanged);
        AutomationProperties.SetAutomationId(Line, AutomationProperties.GetAutomationId(this));
    }

    /// <summary>Carries the caller's automation id down to the line when it is set after construction.</summary>
    private void OnAutomationIdChanged(DependencyObject sender, DependencyProperty property)
        => AutomationProperties.SetAutomationId(Line, AutomationProperties.GetAutomationId(this));

    /// <summary>The value shown on the line.</summary>
    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>How the line is aligned within the control.</summary>
    public TextAlignment TextAlignment
    {
        get => (TextAlignment)GetValue(TextAlignmentProperty);
        set => SetValue(TextAlignmentProperty, value);
    }

    /// <summary>
    /// Starts the rotation when the value changes. The first value is drawn without a transition, because there is
    /// nothing to rotate away from and a first line that faded in would look like a fault on an otherwise still
    /// screen.
    /// </summary>
    private static void OnTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        (sender as RotatingTextView)?.RotateFrom(args.OldValue as string, args.NewValue as string);

    /// <summary>
    /// Shows a new value, rotating to it when there was a line before: a first line that faded in would look like a
    /// fault on an otherwise still screen.
    /// </summary>
    private void RotateFrom(string? oldValue, string? newValue) =>
        _transition.Rotate(Line, Slide, newValue ?? string.Empty, !string.IsNullOrEmpty(oldValue));

    /// <summary>
    /// Keeps the clip the size of the control, so the line travelling in and out is cut off at the field rather
    /// than drawn over whatever sits beside it. Without this the clip stays empty and nothing is drawn at all.
    /// </summary>
    private void OnViewportSizeChanged(object sender, SizeChangedEventArgs args)
        => ViewportClip.Rect = new Rect(0, 0, args.NewSize.Width, args.NewSize.Height);
}
