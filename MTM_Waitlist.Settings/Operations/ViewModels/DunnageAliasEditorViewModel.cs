using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Shared.Models;
using MTM_Waitlist.Module_Shared.Services;

namespace MTM_Waitlist.Module_Settings.ViewModels;

/// <summary>One dunnage part choice in the alias manager's part picker.</summary>
public sealed record DunnageAliasPartOption(int PartId, string Label);

/// <summary>
/// Backs the dunnage note alias manager on the Operations settings page. Aliases live in the receiving store
/// and are read and written through its stored procedures; only the permission handed in by the Settings screen
/// permits an edit.
/// </summary>
public partial class DunnageAliasEditorViewModel : ObservableObject
{
    private readonly IDunnageAliasService _aliasService;
    private readonly IDunnageCatalogueReader _catalogueReader;

    public DunnageAliasEditorViewModel(
        IDunnageAliasService aliasService,
        IDunnageCatalogueReader catalogueReader)
    {
        _aliasService = aliasService ?? throw new ArgumentNullException(nameof(aliasService));
        _catalogueReader = catalogueReader ?? throw new ArgumentNullException(nameof(catalogueReader));
    }

    public ObservableCollection<SetupDunnageAlias> Aliases { get; } = new();

    public ObservableCollection<DunnageAliasPartOption> Parts { get; } = new();

    [ObservableProperty]
    public partial bool CanManageAliases
    {
        get; set;
    }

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
    public partial DunnageAliasPartOption? SelectedPart
    {
        get; set;
    }

    [ObservableProperty]
    public partial string NewAlias
    {
        get; set;
    } = string.Empty;

    public bool HasAliases => Aliases.Count > 0;

    public bool CanAdd => CanManageAliases
        && !IsBusy
        && SelectedPart is not null
        && !string.IsNullOrWhiteSpace(NewAlias);

    public bool CanRemove => CanManageAliases && !IsBusy;

    public void ApplyPermission(bool canManage) => CanManageAliases = canManage;

    partial void OnCanManageAliasesChanged(bool value)
    {
        AddAliasCommand.NotifyCanExecuteChanged();
        RemoveAliasCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanAdd));
        OnPropertyChanged(nameof(CanRemove));
    }

    partial void OnIsBusyChanged(bool value)
    {
        AddAliasCommand.NotifyCanExecuteChanged();
        RemoveAliasCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanAdd));
        OnPropertyChanged(nameof(CanRemove));
    }

    partial void OnSelectedPartChanged(DunnageAliasPartOption? value)
    {
        AddAliasCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanAdd));
    }

    partial void OnNewAliasChanged(string value)
    {
        AddAliasCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanAdd));
    }

    /// <summary>Loads every configured alias and the waitlist dunnage catalogue the alias can point at.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        IsBusy = true;
        try
        {
            var aliases = await _aliasService.GetAliasesAsync(cancellationToken).ConfigureAwait(true);
            var parts = await _catalogueReader.ReadAllAsync(cancellationToken).ConfigureAwait(true);

            ReplaceParts(parts);
            ReplaceAliases(aliases);
            StatusMessage = Aliases.Count == 0
                ? "No dunnage aliases are configured yet."
                : $"{Aliases.Count} dunnage alias(es) configured.";
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error("DunnageAliases", ex, "Loading the dunnage aliases failed.");
            StatusMessage = "The dunnage aliases could not be read right now. Try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private async Task AddAliasAsync()
    {
        if (SelectedPart is null)
        {
            StatusMessage = "Choose a dunnage part first.";
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _aliasService
                .AddAliasAsync(SelectedPart.PartId, NewAlias, CancellationToken.None)
                .ConfigureAwait(true);

            StatusMessage = result.Message;
            if (result.Success)
            {
                NewAlias = string.Empty;
                await ReloadAliasesAsync().ConfigureAwait(true);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("DunnageAliases", ex, "Adding a dunnage alias failed.");
            StatusMessage = "The alias could not be saved. Try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private async Task RemoveAliasAsync(SetupDunnageAlias? alias)
    {
        if (alias is null)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _aliasService
                .RemoveAliasAsync(alias.Id, CancellationToken.None)
                .ConfigureAwait(true);

            StatusMessage = result.Message;
            if (result.Success)
            {
                await ReloadAliasesAsync().ConfigureAwait(true);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("DunnageAliases", ex, $"Removing alias {alias.Id} failed.");
            StatusMessage = "The alias could not be removed. Try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ReloadAliasesAsync()
    {
        var aliases = await _aliasService.GetAliasesAsync(CancellationToken.None).ConfigureAwait(true);
        ReplaceAliases(aliases);
    }

    private void ReplaceAliases(IReadOnlyList<SetupDunnageAlias> aliases)
    {
        Aliases.Clear();
        foreach (var alias in aliases)
        {
            Aliases.Add(alias);
        }

        OnPropertyChanged(nameof(HasAliases));
    }

    private void ReplaceParts(IReadOnlyList<DunnageCataloguePart> parts)
    {
        Parts.Clear();

        foreach (var part in parts
                     .Where(part => int.TryParse(part.Id, out var partId) && partId > 0)
                     .OrderBy(part => PartDisplayName(part), StringComparer.OrdinalIgnoreCase))
        {
            var name = PartDisplayName(part);
            var label = string.IsNullOrWhiteSpace(part.DunnageTypeName)
                ? name
                : $"{name} — {part.DunnageTypeName}";
            Parts.Add(new DunnageAliasPartOption(int.Parse(part.Id, System.Globalization.CultureInfo.InvariantCulture), label));
        }
    }

    private static string PartDisplayName(DunnageCataloguePart part)
    {
        if (!string.IsNullOrWhiteSpace(part.WaitlistName))
        {
            return part.WaitlistName;
        }

        if (!string.IsNullOrWhiteSpace(part.DisplayName))
        {
            return part.DisplayName;
        }

        return part.PartNumber;
    }
}
