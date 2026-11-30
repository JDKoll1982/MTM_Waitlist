using System.Globalization;
using System.Xml.Linq;

namespace MTM_Waitlist.Tests.Module_Waitlist.Controls;

/// <summary>
/// The size an element actually draws at: a numeric <c>FontSize</c>, or the size carried by the type-ramp style
/// the element names.
/// </summary>
/// <remarks>
/// DEV-003 replaces every numeric font size in the two workflows with a type-ramp style (FR-042). A test that
/// asserts how large something is therefore has to read the ramp rather than the attribute, or it would have to
/// be deleted when the substitution lands, which is the opposite of keeping the assertion.
/// </remarks>
internal static class TypeRampSizes
{
    /// <summary>The platform's ramp, by style key and the size that style carries.</summary>
    private static readonly (string Style, double Size)[] s_ramp =
    [
        ("CaptionTextBlockStyle", 12),
        ("BodyStrongTextBlockStyle", 14),
        ("BodyTextBlockStyle", 14),
        ("SubtitleTextBlockStyle", 20),
        ("TitleTextBlockStyle", 28),
        ("TitleLargeTextBlockStyle", 40),
        ("DisplayTextBlockStyle", 68),
    ];

    /// <summary>
    /// The element's size: its own numeric <c>FontSize</c> when it has one, otherwise the size of the ramp style
    /// it names.
    /// </summary>
    /// <param name="element">The element to read.</param>
    /// <returns>The size in points, or 0 when the element sets none.</returns>
    public static double Resolve(XElement element)
    {
        if (double.TryParse((string?)element.Attribute("FontSize"), NumberStyles.Any, CultureInfo.InvariantCulture, out var explicitSize))
        {
            return explicitSize;
        }

        var style = (string?)element.Attribute("Style");
        if (string.IsNullOrEmpty(style))
        {
            return 0;
        }

        foreach (var (key, size) in s_ramp)
        {
            if (style.Contains(key, StringComparison.Ordinal))
            {
                return size;
            }
        }

        return 0;
    }
}
