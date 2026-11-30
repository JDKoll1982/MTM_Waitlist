using CommunityToolkit.WinUI.Animations;

using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

using Windows.UI.ViewManagement;

namespace MTM_Waitlist.Module_Shared.Controls;

/// <summary>
/// The rotation <see cref="RotatingTextView"/> plays when its line is replaced: the line on screen slips away and the
/// line replacing it rises into its place.
/// </summary>
/// <remarks>
/// <para>
/// <b>The system's animation setting is obeyed.</b> With animations switched off the value is replaced outright.
/// Movement somebody has asked not to see is not a decoration to keep, and it is also what a person with a vestibular
/// sensitivity needs.
/// </para>
/// <para>
/// <b>A rapid succession of values settles on the last one.</b> Work can report faster than the transition runs, so a
/// change arriving mid-transition stops the one in flight and starts again from what is on screen. Without that, a
/// value arriving during the fade-out would be overwritten by the fade-out's own ending.
/// </para>
/// </remarks>
internal sealed class RotatingTextTransition
{
    /// <summary>How far, in pixels, a line travels as it comes in and as it goes out.</summary>
    private const double TravelDistance = 10;

    /// <summary>How long one half of the rotation takes. The pair is short enough to read as one movement.</summary>
    private static readonly TimeSpan s_halfDuration = TimeSpan.FromMilliseconds(140);

    /// <summary>Reused for the setting, which is a per-user value that costs a call to read.</summary>
    private static readonly Lazy<UISettings> s_uiSettings = new(() => new UISettings());

    /// <summary>
    /// The rotation in flight, or <c>null</c> when the line is still. A change arriving mid-transition cancels it and
    /// starts again from where the line actually is, so a new value is never overwritten by the ending of the
    /// transition it interrupted.
    /// </summary>
    private CancellationTokenSource? _running;

    /// <summary>
    /// Shows <paramref name="value"/> on <paramref name="line"/>, rotating to it when that is wanted and allowed.
    /// </summary>
    /// <param name="line">The line the value is drawn on.</param>
    /// <param name="value">The value to show.</param>
    /// <param name="animate">Whether to rotate to the value rather than replacing it outright.</param>
    public void Rotate(TextBlock line, TranslateTransform slide, string value, bool animate)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(slide);

        _running?.Cancel();
        _running?.Dispose();

        _running = animate && AnimationsEnabled() ? Start(line, slide, value) : null;

        if (_running is null)
        {
            ShowAtRest(line, slide, value);
        }
    }

    private static CancellationTokenSource? Start(TextBlock line, TranslateTransform slide, string value)
    {
        var rotation = new CancellationTokenSource();

        // What is on screen slips up and goes, starting from wherever the last transition left it. The XAML
        // framework layer is used so the values commit to the same properties the code reads back, which is what
        // makes an interrupted rotation resume from the frame it actually reached.
        AnimationBuilder.Create()
            .Opacity(0, line.Opacity, null, s_halfDuration, null, EasingType.Cubic, EasingMode.EaseInOut, FrameworkLayer.Xaml)
            .Translation(Axis.Y, -TravelDistance, slide.Y, null, s_halfDuration, null, EasingType.Cubic, EasingMode.EaseInOut, FrameworkLayer.Xaml)
            .Start(line, () =>
            {
                if (rotation.IsCancellationRequested)
                {
                    // A newer value has taken over, so this ending belongs to a line nobody is waiting for.
                    return;
                }

                line.Text = value;
                line.Opacity = 0;
                slide.Y = TravelDistance;

                AnimationBuilder.Create()
                    .Opacity(1, 0, null, s_halfDuration, null, EasingType.Cubic, EasingMode.EaseInOut, FrameworkLayer.Xaml)
                    .Translation(Axis.Y, 0, TravelDistance, null, s_halfDuration, null, EasingType.Cubic, EasingMode.EaseInOut, FrameworkLayer.Xaml)
                    .Start(line, () =>
                    {
                        // The resting state is written once the movement ends, so the line is fully drawn and in
                        // its place whether or not the animation's own value was handed back.
                        ShowAtRest(line, slide, value);
                    });
            });

        return rotation;
    }

    /// <summary>Puts the line at rest showing one value: fully drawn, in its own place.</summary>
    /// <param name="line">The line the value is drawn on.</param>
    /// <param name="value">The value to show.</param>
    private static void ShowAtRest(TextBlock line, TranslateTransform slide, string value)
    {
        line.Text = value;
        line.Opacity = 1;
        slide.Y = 0;
    }

    /// <summary>Whether the system is currently animating transitions, honouring the reader's own setting.</summary>
    private static bool AnimationsEnabled()
    {
        try
        {
            return s_uiSettings.Value.AnimationsEnabled;
        }
        catch (Exception)
        {
            // A setting that cannot be read is not a reason to fail a launch: the transition is dropped and the
            // value is still shown.
            return false;
        }
    }
}
