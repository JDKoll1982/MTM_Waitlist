using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media.Imaging;

namespace MTM_Waitlist.GenericRequest.Converters;

/// <summary>
/// Turns the packaged path of a shipped illustration into a bitmap the scrap step can draw.
/// </summary>
/// <remarks>
/// A packaged path (<c>ms-appx:///…</c>) is not a file on disk, so the application's file-path picture rule cannot
/// resolve it and would draw the no-picture artwork for an illustration that is sitting in the package. This is the
/// one converter for pictures the application ships with its own screens rather than ones the plant supplies, and a
/// path it cannot spell as a URI simply draws nothing rather than failing the binding.
/// </remarks>
public sealed partial class GenericRequestImageSourceConverter : IValueConverter
{
    /// <inheritdoc />
    public object? Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is not string path || path.Length == 0)
        {
            return null;
        }

        try
        {
            return new BitmapImage(new Uri(path));
        }
        catch (UriFormatException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException("A packaged picture path is never written back from a bitmap.");
}
