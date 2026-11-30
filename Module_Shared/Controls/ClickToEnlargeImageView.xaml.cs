using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

using Windows.Foundation;

namespace MTM_Waitlist.Module_Shared.Controls;

/// <summary>
/// A content picture that can be enlarged by clicking it: one control, so every surface that draws a picture
/// answers the click the same way and no page carries an image-viewer overlay of its own (FR-028 to FR-032).
/// </summary>
/// <remarks>
/// <para>
/// The enlarged view is the control's own <c>Popup</c>, sized to the page the picture was clicked on. It covers
/// that page, the page stays visible through the backdrop's semi-transparent fill, and a click anywhere on the
/// backdrop closes it. A dialog was rejected here: a dialog draws chrome of its own, is measured against its
/// content rather than the page, and cannot be dismissed by clicking around it, so it can do none of those three
/// things.
/// </para>
/// <para>
/// Which gesture enlarges the picture, how the view is sized and where it is dismissed all live in
/// <see cref="ClickToEnlargeViewer" />; the control keeps the markup, the three properties and the event wiring.
/// </para>
/// </remarks>
public sealed partial class ClickToEnlargeImageView : UserControl
{
    /// <summary>The picture to draw, already resolved through the application's one picture rule.</summary>
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source),
        typeof(ImageSource),
        typeof(ClickToEnlargeImageView),
        new PropertyMetadata(null));

    /// <summary>How the picture fills its frame. The frame decides the size; this decides the fit.</summary>
    public static readonly DependencyProperty StretchProperty = DependencyProperty.Register(
        nameof(Stretch),
        typeof(Stretch),
        typeof(ClickToEnlargeImageView),
        new PropertyMetadata(Stretch.Uniform));

    /// <summary>
    /// How opaque the picture is where it sits. Defaults to fully opaque, so every existing surface is unchanged.
    /// </summary>
    /// <remarks>
    /// A surface that draws a picture <b>behind</b> its own words needs it dimmed to stay readable, but the enlarged
    /// view is reached from the same control and must stay at full strength. The opacity therefore belongs to the
    /// thumbnail alone, which is why it is a property here rather than an <c>Opacity</c> on the control itself —
    /// dimming the control would dim the view it opens.
    /// </remarks>
    public static readonly DependencyProperty ThumbnailOpacityProperty = DependencyProperty.Register(
        nameof(ThumbnailOpacity),
        typeof(double),
        typeof(ClickToEnlargeImageView),
        new PropertyMetadata(1.0));

    private readonly ClickToEnlargeViewer _viewer;

    public ClickToEnlargeImageView()
    {
        InitializeComponent();

        _viewer = new ClickToEnlargeViewer(this, EnlargedView, EnlargedBackdrop, EnlargedPicture, CloseButton, () => Source);

        Loaded += (_, _) => _viewer.ApplyAffordance();

        // The view is closed when the control leaves the tree. These controls live inside virtualized lists, and the
        // popup outlives the control's place in the tree, so it is closed here rather than left covering the page
        // with nothing on the page left to close it.
        Unloaded += (_, _) => _viewer.Close();

        // The picture is clipped to the frame it was given, so a surface that draws it at its own size (Stretch=None)
        // gets the artwork clipped by the card rather than spilling over the surface behind it.
        ThumbnailFrame.SizeChanged += OnThumbnailFrameSizeChanged;
    }

    public ImageSource? Source
    {
        get => (ImageSource?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public Stretch Stretch
    {
        get => (Stretch)GetValue(StretchProperty);
        set => SetValue(StretchProperty, value);
    }

    /// <summary>How opaque the picture is where it sits; the enlarged view is always drawn at full strength.</summary>
    public double ThumbnailOpacity
    {
        get => (double)GetValue(ThumbnailOpacityProperty);
        set => SetValue(ThumbnailOpacityProperty, value);
    }

    private void OnThumbnailFrameSizeChanged(object sender, SizeChangedEventArgs e) =>
        ThumbnailFrame.Clip = new RectangleGeometry
        {
            Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height),
        };

    private void OnThumbnailPointerPressed(object sender, PointerRoutedEventArgs e) => _viewer.HandlePointerPressed(e);

    private void OnThumbnailPointerReleased(object sender, PointerRoutedEventArgs e) => _viewer.HandlePointerReleased(e);

    private void OnThumbnailTapped(object sender, TappedRoutedEventArgs e) => _viewer.HandleTapped(e);

    private void OnEnlargedBackdropTapped(object sender, TappedRoutedEventArgs e) => _viewer.Close();

    /// <summary>A click on the picture is not a dismissal; the backdrop around it is.</summary>
    private void OnEnlargedPictureTapped(object sender, TappedRoutedEventArgs e) => e.Handled = true;

    private void OnCloseClicked(object sender, RoutedEventArgs e) => _viewer.Close();

    private void OnEnlargedBackdropKeyDown(object sender, KeyRoutedEventArgs e) => _viewer.HandleBackdropKeyDown(e);
}
