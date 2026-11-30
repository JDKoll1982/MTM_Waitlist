using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Settings.Services;

namespace MTM_Waitlist.Module_Settings.ViewModels;

/// <summary>
/// Drives the Settings "Computers" management panel (Ref: 9): lists the computer
/// registry and supports add / edit / deactivate / delete. Restricted to
/// Admin / Developer roles.
/// </summary>
public sealed partial class ComputerManagementViewModel : ObservableRecipient
{
    private readonly IComputerRegistryService _computerRegistryService;
    private readonly IMachineFacts _machineFacts;

    public ComputerManagementViewModel(
        IComputerRegistryService computerRegistryService,
        IMachineFacts machineFacts)
    {
        _computerRegistryService = computerRegistryService;
        _machineFacts = machineFacts;
    }

    /// <summary>
    /// Whether the signed-in person may manage the computer registry, answered from
    /// <c>permission.settings.computers</c> rather than from a list of role names kept here (FR-054).
    /// </summary>
    /// <remarks>
    /// The Settings screen asks the permission service once for every gate it and its child view models need, so
    /// this is an answer handed in by <see cref="ApplyPermission"/> rather than a second read. It stays false
    /// until that answer arrives, which is what keeps the registry from being listed for somebody who may not see
    /// it.
    /// </remarks>
    [ObservableProperty]
    public partial bool CanManageComputers
    {
        get; set;
    }

    /// <summary>
    /// Applies the answer the Settings screen read for this screen's one permission and, when it admits the
    /// person, loads the registry.
    /// </summary>
    /// <param name="canManage">Whether the signed-in person holds it.</param>
    /// <summary>
    /// Opens the editor for a registry entry the reader may add, and reads the registry again when one was saved.
    /// </summary>
    /// <remarks>
    /// The permission gate is here rather than in the page, so a reader who may not manage computers never sees the
    /// editor at all. Showing it is handed in because a window is something a view model must not open for itself.
    /// </remarks>
    /// <param name="editor">The editor's own state, configured here for a new entry.</param>
    /// <param name="showEditor">Opens the editor window and reports whether the person saved.</param>
    /// <returns>A task that completes when the editor has closed.</returns>
    public async Task AddComputerAsync(ComputerEditDialogViewModel editor, Func<ComputerEditDialogViewModel, Task<bool>> showEditor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(showEditor);

        if (!CanManageComputers)
        {
            return;
        }

        editor.ConfigureForAdd();

        if (await showEditor(editor).ConfigureAwait(true))
        {
            await LoadAsync().ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Opens the editor for the selected registry entry, and reads the registry again when it was saved.
    /// </summary>
    /// <param name="editor">The editor's own state, configured here for the selected entry.</param>
    /// <param name="showEditor">Opens the editor window and reports whether the person saved.</param>
    /// <returns>A task that completes when the editor has closed.</returns>
    public async Task EditComputerAsync(ComputerEditDialogViewModel editor, Func<ComputerEditDialogViewModel, Task<bool>> showEditor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(showEditor);

        if (!CanManageComputers || SelectedComputer is not { } selected)
        {
            return;
        }

        editor.ConfigureForEdit(selected);

        if (await showEditor(editor).ConfigureAwait(true))
        {
            await LoadAsync().ConfigureAwait(true);
        }
    }
    public void ApplyPermission(bool canManage)
    {
        CanManageComputers = canManage;

        if (canManage)
        {
            // The registry is only readable by somebody who may manage it, so the load is the answer's
            // consequence rather than a second decision.
            _ = LoadAsync();
        }
    }

    public bool IsComputersPanelVisible => CanManageComputers && MatchesSearch(
        "computer",
        "computers",
        "registry",
        "mac",
        "display name",
        string.Join(" ", Computers.Select(record => record.GetDisplayLabel())));

    [ObservableProperty]
    public partial bool IsBusy
    {
        get; set;
    }

    [ObservableProperty]
    public partial string StatusMessage
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial ComputerRecord? SelectedComputer
    {
        get; set;
    }

    public bool CanEditSelected => CanManageComputers && SelectedComputer is not null;

    partial void OnSelectedComputerChanged(ComputerRecord? value) => OnPropertyChanged(nameof(CanEditSelected));

    public ObservableCollection<ComputerRecord> Computers { get; } = new();

    [ObservableProperty]
    public partial string SearchQuery
    {
        get; set;
    } = string.Empty;

    partial void OnSearchQueryChanged(string value) => OnPropertyChanged(nameof(IsComputersPanelVisible));

    public async Task LoadAsync()
    {
        if (!CanManageComputers)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var currentComputerName = ResolveCurrentComputerName();
            var computers = await _computerRegistryService.GetAllComputersAsync().ConfigureAwait(true);
            foreach (var computer in computers)
            {
                computer.IsCurrentComputer = !string.IsNullOrWhiteSpace(currentComputerName)
                    && string.Equals(computer.ComputerName, currentComputerName, StringComparison.OrdinalIgnoreCase);
            }

            ReplaceCollectionValues(Computers, computers);
            SelectedComputer = Computers.FirstOrDefault();
            StatusMessage = string.Empty;
            OnPropertyChanged(nameof(IsComputersPanelVisible));
        }
        catch (Exception ex)
        {
            StatusMessage = $"Unable to load computers: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private string ResolveCurrentComputerName()
    {
        if (!string.IsNullOrWhiteSpace(_machineFacts.Hostname))
        {
            return _machineFacts.Hostname.Trim();
        }

        return Environment.MachineName.Trim();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteAsync(ComputerRecord? computer)
    {
        if (!CanManageComputers || computer is null)
        {
            return;
        }

        try
        {
            var deleted = await _computerRegistryService.DeleteComputerAsync(computer.Id).ConfigureAwait(true);
            if (deleted)
            {
                Computers.Remove(computer);
                if (ReferenceEquals(SelectedComputer, computer))
                {
                    SelectedComputer = Computers.FirstOrDefault();
                }

                StatusMessage = $"Computer '{computer.GetDisplayLabel()}' deleted.";
            }
            else
            {
                StatusMessage = "Unable to delete this computer.";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Unable to delete this computer: {ex.Message}";
        }
    }

    private bool MatchesSearch(params string[] values)
    {
        var query = SearchQuery?.Trim();
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        return values.Any(value =>
            !string.IsNullOrWhiteSpace(value) && value.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private static void ReplaceCollectionValues(ObservableCollection<ComputerRecord> targetCollection, IEnumerable<ComputerRecord> values)
    {
        targetCollection.Clear();
        foreach (var value in values
                     .GroupBy(item => item.Id)
                     .Select(group => group.First())
                     .OrderBy(item => item.GetDisplayLabel(), StringComparer.OrdinalIgnoreCase))
        {
            targetCollection.Add(value);
        }
    }
}
