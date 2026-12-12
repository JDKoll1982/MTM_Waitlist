using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;

using MTM_Waitlist.GenericRequest.Models;

namespace MTM_Waitlist.GenericRequest.Converters;

/// <summary>
/// Paints the slim accent bar down the left edge of a part row in the colour of the system that supplied it: green
/// for Infor Visual and amber for the WIP floor.
/// </summary>
/// <remarks>
/// The two colours are the palette's own brush resources rather than literals, so the row and the column agree by
/// reading one key each and a theme change moves both. The rows are drawn by one shared template for both columns,
/// which is why the colour comes from the item rather than from the container that holds it.
/// </remarks>
public sealed partial class GenericRequestPartAccentConverter : IValueConverter
{
    /// <summary>The accent a WIP floor row wears.</summary>
    private const string WipKey = "GenericRequestWipAccentBrush";

    /// <summary>The accent an Infor Visual row wears.</summary>
    private const string VisualKey = "GenericRequestVisualAccentBrush";

    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var key = value is SequenceSource.WipFloor ? WipKey : VisualKey;

        return Application.Current.Resources.TryGetValue(key, out var brush) && brush is Brush resolved
            ? resolved
            : new SolidColorBrush(Colors.Gray);
    }

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException("A row's accent is chosen by its source and never written back.");
}
