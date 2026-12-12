using MTM_Waitlist.Module_Core.Helpers;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// The picture and the one-line description each shipped scrap type wears on the scrap step.
/// </summary>
/// <remarks>
/// <para>
/// The plant's own list of scrap types is <see cref="Module_Core.Services.ScrapTypeCatalog"/>, and that list is the
/// contract: the names here are that list's names, matched without regard to case or surrounding spaces, and a type
/// the catalogue does not describe still reaches the step. What this adds is presentation only, because a scrap type
/// the plant adds later is a name the picker still has to offer — a missing entry leaves its card with its name and no
/// picture, never off the list.
/// </para>
/// <para>
/// The pictures ship with the application under <c>Assets/Scrap</c>, one per type, cropped from the shop's artwork
/// sheet and named for the type they show. They are not part of the shared picture store: a scrap type is a fixed
/// piece of the flow rather than a part someone photographs, so it is the same picture on every machine.
/// </para>
/// </remarks>
public static class GenericRequestScrapCatalogue
{
    /// <summary>What one scrap type draws: the description under its name and the picture beside it.</summary>
    /// <param name="DescriptionKey">The resource key holding the one-line description, or empty when none is shipped.</param>
    /// <param name="IllustrationPath">The packaged illustration's path, or empty when none is shipped.</param>
    public sealed record Presentation(string DescriptionKey, string IllustrationPath)
    {
        /// <summary>The description, ready to draw, or empty when this type has none.</summary>
        public string Description => DescriptionKey.GetLocalized();
    }

    private static readonly Presentation s_none = new(string.Empty, string.Empty);

    private static readonly IReadOnlyDictionary<string, Presentation> s_types =
        new Dictionary<string, Presentation>(StringComparer.OrdinalIgnoreCase)
        {
            ["3003 Aluminum"] = new(
                "GenericRequest_Scrap_Desc3003Aluminum.Text",
                "ms-appx:///Assets/Scrap/3003-aluminum.png"),
            ["5052 aluminum"] = new(
                "GenericRequest_Scrap_Desc5052Aluminum.Text",
                "ms-appx:///Assets/Scrap/5052-aluminum.png"),
            ["Galvanized Steel"] = new(
                "GenericRequest_Scrap_DescGalvanizedSteel.Text",
                "ms-appx:///Assets/Scrap/galvanized-steel.png"),
            ["Steel"] = new(
                "GenericRequest_Scrap_DescSteel.Text",
                "ms-appx:///Assets/Scrap/steel.png"),
            ["Skeleton"] = new(
                "GenericRequest_Scrap_DescSkeleton.Text",
                "ms-appx:///Assets/Scrap/skeleton.png"),
            ["Gaylord"] = new(
                "GenericRequest_Scrap_DescGaylord.Text",
                "ms-appx:///Assets/Scrap/gaylord.png"),
        };

    /// <summary>The presentation a scrap type wears, or nothing when the type is one this catalogue does not describe.</summary>
    /// <param name="scrapType">The type's name, as the plant's list spells it.</param>
    public static Presentation For(string? scrapType)
    {
        var candidate = scrapType?.Trim();

        return string.IsNullOrEmpty(candidate) ? s_none
            : s_types.TryGetValue(candidate, out var presentation) ? presentation
            : s_none;
    }
}
