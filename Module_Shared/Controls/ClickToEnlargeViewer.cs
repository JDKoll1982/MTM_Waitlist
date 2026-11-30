using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;

using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

namespace MTM_Waitlist.Module_Shared.Controls;

/// <summary>
/// The enlarged view behind <see cref="ClickToEnlargeImageView"/>: the popup, the gesture that opens it, the sizing
/// that makes it cover the page, and the three ways it is dismissed.
/// </summary>
/// <remarks>
/// <para>
/// <b>The gesture follows the host.</b> Where the picture stands on its own, a plain click enlarges it. Where the
/// picture is part of something that acts on a click — inside a button, or inside a list row that raises
/// <c>ItemClick</c> or selects on a click — a plain click belongs to that host, and <b>Shift+click</b> is what
/// enlarges the picture. The nearest host decides, and it is worked out from the picture's own place in the tree
/// rather than declared per surface, so a card list that does not act on a click keeps the click and a card moved
/// into one that does cannot quietly take it away.
/// </para>
/// <para>
/// <b>Dismissing it</b>: the backdrop around the picture, the X in the top-right corner, and <c>Esc</c>. A click on
/// the picture itself is not a dismissal, so a reader looking closely at it does not lose it.
/// </para>
/// <para>
/// <b>Whether a click does anything at all</b> is a per-person preference (on by default). It is read from the host's
/// services; when no host is present (a designer, a unit test, a control hosted outside the app) the documented
/// default is used, so the picture is still enlargeable rather than dead.
/// </para>
/// </remarks>
internal sealed class ClickToEnlargeViewer
{
    /// <summary>
    /// The edge kept free around the enlarged picture. The picture's own margin and the size cap both use it, so the
    /// backdrop stays clickable all the way round and the close button never sits on the picture.
    /// </summary>
    private const double PictureMargin = 64;

    private readonly FrameworkElement _owner;
    private readonly Popup _popup;
    private readonly FrameworkElement _backdrop;
    private readonly FrameworkElement _picture;
    private readonly Control _closeButton;
    private readonly Func<ImageSource?> _source;

    private IPictureEnlargePreference? _enlargePreference;
    private XamlRoot? _sizedRoot;

    /// <summary>
    /// Set while an enlarging press is the reason the view is open, so the tap and the release that follow the same
    /// gesture are claimed here instead of being handed to the host around the picture.
    /// </summary>
    private bool _enlargedOnPress;

    /// <summary>Creates the viewer over the elements the control declares.</summary>
    /// <param name="owner">The control the picture is drawn in.</param>
    /// <param name="popup">The popup that carries the enlarged view.</param>
    /// <param name="backdrop">The backdrop that covers the page and closes the view when it is clicked.</param>
    /// <param name="picture">The enlarged picture.</param>
    /// <param name="closeButton">The X in the corner.</param>
    /// <param name="source">Reads the picture the control is currently drawing.</param>
    public ClickToEnlargeViewer(
        FrameworkElement owner,
        Popup popup,
        FrameworkElement backdrop,
        FrameworkElement picture,
        Control closeButton,
        Func<ImageSource?> source)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        _popup = popup ?? throw new ArgumentNullException(nameof(popup));
        _backdrop = backdrop ?? throw new ArgumentNullException(nameof(backdrop));
        _picture = picture ?? throw new ArgumentNullException(nameof(picture));
        _closeButton = closeButton ?? throw new ArgumentNullException(nameof(closeButton));
        _source = source ?? throw new ArgumentNullException(nameof(source));
    }

    /// <summary>
    /// Offers the hint only while a click would do something, and names the gesture that applies here. With the
    /// feature switched off the picture keeps its name and loses the tooltip, so nothing announces an action that
    /// will not happen (FR-031).
    /// </summary>
    public void ApplyAffordance()
    {
        ToolTipService.SetToolTip(
            _owner,
            IsEnlargingOffered
                ? (IsClickSpokenFor ? "Shared_ClickToEnlarge.ShiftTooltip" : "Shared_ClickToEnlarge.Tooltip").GetLocalized()
                : null);

        // The X carries the same wording as the board's close, so the affordance is announced rather than being an
        // unlabelled glyph.
        var closeWording = "Shared_ClickToEnlarge.CloseButton".GetLocalized();
        AutomationProperties.SetName(_closeButton, closeWording);
        ToolTipService.SetToolTip(_closeButton, closeWording);
    }

    /// <summary>
    /// Takes an enlarging press, so the button or the list row around the picture never acts on that click.
    /// </summary>
    /// <param name="e">The press, which is marked handled when it opened the view.</param>
    public void HandlePointerPressed(PointerRoutedEventArgs e)
    {
        ApplyAffordance();

        if (!IsEnlargingOffered || !IsClickSpokenFor || !IsShiftHeld(e) || _owner.XamlRoot is null)
        {
            return;
        }

        // The press is answered here, so the tap that follows is the same gesture arriving a second time and is
        // claimed for this control in HandleTapped rather than handed to the host.
        _enlargedOnPress = true;
        Show();
        e.Handled = true;
    }

    /// <summary>Whether the pointer's release belongs to an enlarging press, which the host must not act on.</summary>
    /// <param name="e">The release, which is marked handled when it ends an enlarging press.</param>
    public void HandlePointerReleased(PointerRoutedEventArgs e)
    {
        if (_enlargedOnPress)
        {
            e.Handled = true;
        }
    }

    /// <summary>
    /// Answers a tap on the picture: the second half of an enlarging press is swallowed, and any other tap enlarges
    /// when the feature is on and the click is not already spoken for.
    /// </summary>
    /// <param name="e">The tap, which is marked handled when it should go no further.</param>
    public void HandleTapped(TappedRoutedEventArgs e)
    {
        if (_enlargedOnPress)
        {
            // The Shift+click was already answered on the press. The host around the picture acts on a tap - it
            // selects the row, or raises ItemClick - and letting it act here opened the request behind the
            // enlarged view and took the view down with it, so the click looked as if it had done nothing. The
            // tap is swallowed instead, and swallowing it is what lets the view stay open.
            _enlargedOnPress = false;
            e.Handled = true;
            return;
        }

        // The preference is re-read here as well as on load: the store answers after start-up, and a reader who
        // has just switched the feature off should not get one more enlarging out of the open screen.
        ApplyAffordance();

        if (!IsEnlargingOffered || IsClickSpokenFor || _owner.XamlRoot is null)
        {
            return;
        }

        Show();
    }

    /// <summary>Closes the view on <c>Esc</c>, which is handled where the focus is.</summary>
    /// <param name="e">The key, which is marked handled when it closed the view.</param>
    public void HandleBackdropKeyDown(KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape)
        {
            return;
        }

        Close();
        e.Handled = true;
    }

    /// <summary>Opens the enlarged view over the page the picture was clicked on.</summary>
    public void Show()
    {
        if (_popup.IsOpen)
        {
            return;
        }

        SizeToPage();

        AutomationProperties.SetName(_backdrop, PictureDescription());

        _popup.IsOpen = true;

        // Focus goes to the close button, which is also what puts the keyboard inside the popup: a Popup does not
        // fire key events of its own, so Esc is handled on its child and only reaches that child while focus is in
        // there.
        _closeButton.Focus(FocusState.Programmatic);
    }

    /// <summary>Closes the enlarged view and stops following the page's size.</summary>
    public void Close()
    {
        if (!_popup.IsOpen)
        {
            return;
        }

        _popup.IsOpen = false;

        if (_sizedRoot is not null)
        {
            _sizedRoot.Changed -= OnPageSizeChanged;
            _sizedRoot = null;
        }
    }

    /// <summary>
    /// Sizes the view to the page it covers and puts it at the page's own origin. A popup measures to its child and is
    /// placed where it sits in the layout, so the backdrop is given the page's size and offset back to the page's
    /// top-left: the page stays visible through the backdrop's semi-transparent fill, every point on it is a click
    /// target that closes the view, and the picture is capped to the same rectangle.
    /// </summary>
    private void SizeToPage()
    {
        if (_owner.XamlRoot is not { } page)
        {
            return;
        }

        // Rounded up: a fractional page size must not leave a sliver of the page uncovered along an edge, where a
        // click would reach the page behind the view.
        var width = Math.Ceiling(page.Size.Width);
        var height = Math.Ceiling(page.Size.Height);

        _backdrop.Width = width;
        _backdrop.Height = height;

        _picture.MaxWidth = Math.Max(1, width - (2 * PictureMargin));
        _picture.MaxHeight = Math.Max(1, height - (2 * PictureMargin));

        // A popup is placed where it sits in the layout — beside the picture that opened it — so it is offset back
        // to the page's origin. Without this the backdrop would be drawn next to the thumbnail rather than over
        // the page, and only part of it would be inside the window.
        if (_popup.Parent is UIElement host && page.Content is UIElement content)
        {
            var origin = host.TransformToVisual(content).TransformPoint(new Point(0, 0));
            _popup.HorizontalOffset = -origin.X;
            _popup.VerticalOffset = -origin.Y;
        }

        if (_sizedRoot is null)
        {
            // Maximizing or resizing the window while the view is open would otherwise leave the backdrop behind
            // the page's new edge, with the area beyond it neither dimmed nor clickable.
            _sizedRoot = page;
            _sizedRoot.Changed += OnPageSizeChanged;
        }
    }

    private void OnPageSizeChanged(XamlRoot sender, XamlRootChangedEventArgs args) => SizeToPage();

    /// <summary>
    /// The preference, resolved once from the host's services. A missing host is not an error: the control then
    /// behaves as the shipped default (enlarging on), which is also what a reader with an unreachable store gets.
    /// </summary>
    private IPictureEnlargePreference? Preference
    {
        get
        {
            if (_enlargePreference is null)
            {
                try
                {
                    _enlargePreference = App.GetService<IPictureEnlargePreference>();
                }
                catch (Exception)
                {
                    _enlargePreference = null;
                }
            }

            return _enlargePreference;
        }
    }

    private bool IsEnlargingOffered => _source() is not null && (Preference?.IsEnabled ?? true);

    /// <summary>
    /// Whether a plain click on this picture already belongs to something else: a picture inside a button, or inside a
    /// list row that acts on a click, cannot answer a plain click itself without the reader losing the action they were
    /// aiming at. Those pictures enlarge on Shift+click instead.
    /// </summary>
    /// <remarks>
    /// The host is read from the picture's ancestors rather than declared by each surface, and the <b>nearest</b> host
    /// decides: a button around the picture, or the first list it sits in. The walk stops at that list either way, so a
    /// card list that does not act on a click (the Settings dunnage lists, whose action is their own Hide and Show
    /// buttons) leaves the click to the picture even when the page around it is a list of some other kind.
    /// </remarks>
    private bool IsClickSpokenFor
    {
        get
        {
            for (var ancestor = VisualTreeHelper.GetParent(_owner); ancestor is not null; ancestor = VisualTreeHelper.GetParent(ancestor))
            {
                switch (ancestor)
                {
                    case ButtonBase:
                        return true;

                    // The first list is the one this picture's row belongs to, whatever sits around it.
                    case ListViewBase list:
                        return list.IsItemClickEnabled || list.SelectionMode != ListViewSelectionMode.None;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Whether Shift was held for this pointer event. Both the event's own modifiers and the keyboard's current state
    /// are consulted, because neither is dependable on its own: a mouse pointer event does not always carry the
    /// modifiers that were down when it was created, and the keyboard's state read at handling time does not always see
    /// the Shift of the very click being handled.
    /// </summary>
    private static bool IsShiftHeld(PointerRoutedEventArgs e)
    {
        if ((e.KeyModifiers & VirtualKeyModifiers.Shift) == VirtualKeyModifiers.Shift)
        {
            return true;
        }

        try
        {
            return (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift) & CoreVirtualKeyStates.Down)
                == CoreVirtualKeyStates.Down;
        }
        catch (Exception)
        {
            // No window to ask (a designer, a unit test, a control hosted outside the app): the event's own
            // modifiers remain the answer, which is what they were before this fallback existed.
            return false;
        }
    }

    /// <summary>The consumer's name for the picture, or this control's own wording when it was given none.</summary>
    private string PictureDescription()
    {
        var name = AutomationProperties.GetName(_owner);

        return string.IsNullOrWhiteSpace(name)
            ? "Shared_ClickToEnlarge.ViewerName".GetLocalized()
            : name;
    }
}
