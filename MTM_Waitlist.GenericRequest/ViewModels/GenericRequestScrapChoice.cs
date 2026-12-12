using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using MTM_Waitlist.GenericRequest.Models;

namespace MTM_Waitlist.GenericRequest.ViewModels;

/// <summary>One scrap type as the step draws it: its name, its one-line description, its picture, and its chosen state.</summary>
/// <remarks>
/// The answer itself is the type's name, which is what the draft keeps and what the plant's arrangement already uses.
/// The card carries its own command, so pressing it needs nothing from the item's data context: the click is the
/// button's, and the button already knows which card it is.
/// </remarks>
public sealed partial class GenericRequestScrapChoice : ObservableObject
{
    private readonly Action<GenericRequestScrapChoice> _select;

    public GenericRequestScrapChoice(GenericRequestScrapOption option, Action<GenericRequestScrapChoice> select)
    {
        ArgumentNullException.ThrowIfNull(option);
        ArgumentNullException.ThrowIfNull(select);

        ScrapType = option.ScrapType;
        Description = option.Description;
        IllustrationPath = option.IllustrationPath;
        _select = select;
        SelectCommand = new RelayCommand(() => _select(this));
    }

    /// <summary>States this type as the answer.</summary>
    public IRelayCommand SelectCommand { get; }

    /// <summary>The type's name, in the plant's wording, which is the whole of the answer (FR-002, FR-006).</summary>
    public string ScrapType { get; }

    /// <summary>The one-line description under the name, or empty when this type ships none.</summary>
    public string Description { get; }

    /// <summary>The illustration beside the name, from the app package, or empty when this type ships none.</summary>
    public string IllustrationPath { get; }

    /// <summary>Whether the card draws a description line at all.</summary>
    public bool HasDescription => Description.Length > 0;

    /// <summary>Whether this is the type the requester pointed at.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
