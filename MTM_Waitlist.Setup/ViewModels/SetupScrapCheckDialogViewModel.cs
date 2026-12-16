using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Setup.Models;

namespace MTM_Waitlist.Module_Setup.ViewModels;

/// <summary>
/// Shows the scrap names the work order's subordinate parts state, one line per part and field. The reader picks the
/// line whose scrap type is the right one for the job and the window hands that scrap type back to the Scrap Type card.
/// </summary>
public partial class SetupScrapCheckDialogViewModel : ObservableRecipient
{
    [ObservableProperty]
    public partial ObservableCollection<SetupScrapNameMatch> Matches
    {
        get; set;
    } = new();

    [ObservableProperty]
    public partial SetupScrapNameMatch? SelectedMatch
    {
        get; set;
    }

    [ObservableProperty]
    public partial string WorkOrderText
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial string SequenceText
    {
        get; set;
    } = string.Empty;

    public bool HasSelection => SelectedMatch is not null;

    /// <summary>The scrap type the reader accepted, or <c>null</c> when the window was dismissed.</summary>
    public string? AcceptedScrapType { get; private set; }

    public string TitleText => LocalizeOrDefault("Setup_ScrapCheck.Title", "Scrap names on this work order");

    public string AcceptText => LocalizeOrDefault("Setup_ScrapCheck.Accept", "Use Scrap Type");

    public string CancelText => LocalizeOrDefault("Setup_ScrapCheck.Cancel", "Cancel");

    public string InstructionText => LocalizeOrDefault(
        "Setup_ScrapCheck.Instruction",
        "These are the scrap names the work order's subordinate parts state. Pick the right one and choose Use Scrap Type.");

    partial void OnSelectedMatchChanged(SetupScrapNameMatch? value) => OnPropertyChanged(nameof(HasSelection));

    public void Initialize(
        string normalizedWorkOrder,
        string sequenceNumber,
        IReadOnlyList<SetupScrapNameMatch> matches)
    {
        WorkOrderText = normalizedWorkOrder;
        SequenceText = sequenceNumber;
        Matches = new ObservableCollection<SetupScrapNameMatch>(matches ?? Array.Empty<SetupScrapNameMatch>());
        SelectedMatch = Matches.FirstOrDefault();
    }

    /// <summary>Records the chosen scrap type when the host accepts the window; nothing when it was dismissed.</summary>
    public void Complete(bool accepted)
    {
        AcceptedScrapType = accepted ? SelectedMatch?.ScrapType : null;
    }

    public void AcceptRow(SetupScrapNameMatch? row)
    {
        if (row is not null)
        {
            SelectedMatch = row;
        }
    }

    private static string LocalizeOrDefault(string key, string fallback)
    {
        var localized = key.GetLocalized();
        return string.IsNullOrWhiteSpace(localized) || string.Equals(localized, key, StringComparison.Ordinal)
            ? fallback
            : localized;
    }
}
