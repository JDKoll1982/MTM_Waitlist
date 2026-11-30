using System.ComponentModel;
using System.Globalization;

using MTM_Waitlist.Module_Core.Helpers;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// A sequence one or more systems attribute to the accepted part.
/// </summary>
/// <param name="Sequence">The sequence number, always a usable one.</param>
/// <param name="Description">What stands at that sequence, or empty when nothing is recorded.</param>
/// <param name="Sources">Every system that supplied this number, once each, in the fixed source order.</param>
/// <param name="OperationStatus">The Infor Visual operation status code, or empty when it records none.</param>
/// <param name="IsLastOperation">
/// True when nothing later on the same work order is still to be run, which is the plant's own test for the
/// finished good: its tag prints the FG format for the last operation and the WIP format for every other one.
/// </param>
/// <param name="NextResource">
/// The resource the part goes to after this operation, which is the line a WIP tag prints. "Outside Service" is
/// one of those names and not a type of its own, because subcontracted work is routed to the OUTSIDE_SERVICE shop
/// resource. Empty for the last operation, which has nowhere further to go.
/// </param>
/// <param name="HasCancelledOnlyOperations">True when every operation behind the number is cancelled.</param>
public sealed record GenericRequestSequenceOption(
    string Sequence,
    string Description,
    IReadOnlyList<SequenceSource> Sources,
    string OperationStatus,
    bool IsLastOperation,
    string NextResource,
    bool HasCancelledOnlyOperations) : INotifyPropertyChanged
{
    private bool _isSelected;

    /// <summary>Raised when the card's own state changes, which is what the chosen outline follows.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Whether this card is the sequence the requester chose. The choice lives on the card rather than on the grid's
    /// selection, which is how every other card list in this flow draws the one that was picked.
    /// </summary>
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    /// <summary>
    /// Where this sequence is inventoried, as the card says it: each system holding it, named once, in the fixed
    /// source order. A sequence both systems know reads "Inventoried With: Visual, WIP Application".
    /// </summary>
    public string InventoriedWith => string.Format(
        CultureInfo.CurrentCulture,
        "{0}: {1}",
        "GenericRequest_Part_InventoriedWith_Label.Text".GetLocalized(),
        string.Join(", ", Sources.Select(SequenceSourceNames.SystemOf).Distinct(StringComparer.CurrentCulture)));

    /// <summary>
    /// Every source that supplied this number, joined by its stable name, which is what the request records
    /// (FR-016). The recorded value does not change with the machine's language; only the drawn one does.
    /// </summary>
    public string SourceCodes => string.Join(", ", Sources.Select(source => source.ToString()));
}
