using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Shared.Models;
using MTM_Waitlist.Module_Shared.Services;

namespace MTM_Waitlist.Module_Settings.ViewModels;

/// <summary>One dunnage part the linked-items manager offers as a source, or as a part it can be linked to.</summary>
public sealed record DunnageLinkPartOption(int PartId, string Name, string Category, string PartNumber)
{
    /// <summary>
    /// What the source picker shows for the part: its part number, falling back to the waitlist name when the
    /// part number is blank. The dropdown rows render this through <see cref="ToString"/> so the auto-complete
    /// list reads as part numbers rather than as the record's fields.
    /// </summary>
    public string DisplayText => string.IsNullOrWhiteSpace(PartNumber) ? Name : PartNumber;

    public override string ToString() => DisplayText;
}

/// <summary>One row of the link manager's part table: the part and whether it is linked to the chosen source.</summary>
public partial class DunnageLinkCandidateRow : ObservableObject
{
    private bool _suppressLinkChange;

    public DunnageLinkCandidateRow(DunnageLinkPartOption part, bool isLinked)
    {
        Part = part ?? throw new ArgumentNullException(nameof(part));
        IsLinked = isLinked;
    }

    public DunnageLinkPartOption Part { get; }

    public int PartId => Part.PartId;

    /// <summary>The waitlist name a person reads for the part.</summary>
    public string Name => Part.Name;

    /// <summary>The dunnage category the part belongs to.</summary>
    public string Category => Part.Category;

    [ObservableProperty]
    public partial bool IsLinked
    {
        get; set;
    }

    /// <summary>Whether a change is the screen restoring the box rather than a person ticking or clearing it.</summary>
    internal bool IsLinkChangeSuppressed => _suppressLinkChange;

    /// <summary>Sets the box without the manager treating the change as a person ticking or clearing it.</summary>
    internal void SetIsLinkedQuietly(bool value)
    {
        _suppressLinkChange = true;
        try
        {
            IsLinked = value;
        }
        finally
        {
            _suppressLinkChange = false;
        }
    }
}

/// <summary>
/// Backs the Linked Non-Inventoried Items panel on the Operations settings page. A link joins a dunnage part (the
/// source) to the dunnage parts Setup adds to the job with it; the link is one way and only ever followed one hop.
/// Links live in the receiving store and are read and written through its stored procedures; only the permission
/// handed in by the Settings screen permits an edit.
/// </summary>
public partial class DunnagePartLinkEditorViewModel : ObservableObject
{
    private const int SourceSuggestionLimit = 50;

    private readonly IDunnagePartLinkService _linkService;
    private readonly IDunnageCatalogueReader _catalogueReader;

    private IReadOnlyList<DunnageLinkPartOption> _allParts = Array.Empty<DunnageLinkPartOption>();
    private IReadOnlyList<SetupDunnagePartLink> _links = Array.Empty<SetupDunnagePartLink>();
    private bool _suppressSourceTextChange;

    public DunnagePartLinkEditorViewModel(
        IDunnagePartLinkService linkService,
        IDunnageCatalogueReader catalogueReader)
    {
        _linkService = linkService ?? throw new ArgumentNullException(nameof(linkService));
        _catalogueReader = catalogueReader ?? throw new ArgumentNullException(nameof(catalogueReader));
    }

    /// <summary>The parts offered as the person types in the source picker.</summary>
    public ObservableCollection<DunnageLinkPartOption> SourceSuggestions { get; } = new();

    /// <summary>The parts that may be linked to the chosen source, with a box showing which are linked.</summary>
    public ObservableCollection<DunnageLinkCandidateRow> Candidates { get; } = new();

    /// <summary>The parts currently linked to the chosen source, one card each.</summary>
    public ObservableCollection<SetupDunnagePartLink> LinkedParts { get; } = new();

    [ObservableProperty]
    public partial bool CanManageLinks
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

    /// <summary>What is typed in the source picker's auto-complete box.</summary>
    [ObservableProperty]
    public partial string SourceSearchText
    {
        get; set;
    } = string.Empty;

    /// <summary>The dunnage part whose links the panel is editing.</summary>
    [ObservableProperty]
    public partial DunnageLinkPartOption? SelectedSource
    {
        get; set;
    }

    /// <summary>The text the left table is narrowed by: the part's name, its part number or its category.</summary>
    [ObservableProperty]
    public partial string FilterText
    {
        get; set;
    } = string.Empty;

    public bool HasSelectedSource => SelectedSource is not null;

    public bool HasCandidates => Candidates.Count > 0;

    public bool HasLinkedParts => LinkedParts.Count > 0;

    /// <summary>
    /// The counter under the available-parts search: how many of the parts shown on the left are linked to the
    /// chosen part.
    /// </summary>
    public string CandidatesSummary
    {
        get
        {
            if (SelectedSource is null)
            {
                return "Choose a dunnage part above to see the parts it can link to.";
            }

            if (Candidates.Count == 0)
            {
                return "No other dunnage parts match the search.";
            }

            var linked = Candidates.Count(row => row.IsLinked);
            var shown = Candidates.Count == 1 ? "1 shown part" : $"{Candidates.Count} shown parts";
            return linked == 0
                ? $"{shown} — nothing linked yet"
                : $"{linked} of {shown} linked";
        }
    }

    /// <summary>The right-hand list's heading: the chosen part's part number and how many parts are linked to it.</summary>
    public string LinkedPartsHeader => SelectedSource is null
        ? "Linked parts"
        : $"Linked to {SelectedSource.DisplayText} ({LinkedParts.Count})";

    /// <summary>
    /// The footer sentence that states the relationship the reader is looking at: what Setup adds when the
    /// chosen part is added.
    /// </summary>
    public string RelationshipSummary
    {
        get
        {
            var source = SelectedSource;
            if (source is null)
            {
                return "No dunnage part chosen yet. Choose one above to see and edit its linked parts.";
            }

            if (LinkedParts.Count == 0)
            {
                return $"{source.DisplayText} has no linked parts yet. Tick a part on the left to add one.";
            }

            var linkedNames = string.Join(", ", LinkedParts.Select(link => link.LinkedDisplayName));
            return $"When {source.DisplayText} is added in Setup, these parts are added with it: {linkedNames}.";
        }
    }

    public bool CanRemove => CanManageLinks && !IsBusy;

    /// <summary>
    /// The most recent link change a tick or a clear of a row's box started, so a caller that cannot await the
    /// event handler can wait for the change to be saved.
    /// </summary>
    public Task PendingChange { get; private set; } = Task.CompletedTask;

    public void ApplyPermission(bool canManage) => CanManageLinks = canManage;

    partial void OnCanManageLinksChanged(bool value)
    {
        RemoveLinkCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanRemove));
    }

    partial void OnIsBusyChanged(bool value)
    {
        RemoveLinkCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanRemove));
    }

    partial void OnSourceSearchTextChanged(string value)
    {
        if (_suppressSourceTextChange)
        {
            return;
        }

        UpdateSourceSuggestions(value);

        if (SelectedSource is not null
            && !string.Equals(value?.Trim(), SelectedSource.DisplayText, StringComparison.Ordinal))
        {
            SelectedSource = null;
        }
    }

    partial void OnSelectedSourceChanged(DunnageLinkPartOption? value) => ApplyFilter();

    partial void OnFilterTextChanged(string value) => ApplyFilter();

    /// <summary>Loads every configured link and the waitlist dunnage catalogue the links can name.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        IsBusy = true;
        try
        {
            var links = await _linkService.GetLinksAsync(cancellationToken).ConfigureAwait(true);
            var parts = await _catalogueReader.ReadAllAsync(cancellationToken).ConfigureAwait(true);

            _links = links;
            ReplaceParts(parts);
            ApplyFilter();
            StatusMessage = _links.Count == 0
                ? "No linked non-inventoried items are configured yet."
                : $"{_links.Count} linked non-inventoried item link(s) configured.";
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error("DunnagePartLinks", ex, "Loading the linked non-inventoried items failed.");
            StatusMessage = "The linked non-inventoried items could not be read right now. Try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Fills the source picker's suggestions from what has been typed into it.</summary>
    public void UpdateSourceSuggestions(string? text)
    {
        SourceSuggestions.Clear();

        var filter = text?.Trim() ?? string.Empty;
        if (filter.Length == 0)
        {
            return;
        }

        foreach (var part in _allParts.Where(part => MatchesFilter(part, filter)).Take(SourceSuggestionLimit))
        {
            SourceSuggestions.Add(part);
        }
    }

    /// <summary>Makes the chosen dunnage part the source whose links the panel shows.</summary>
    public void SelectSource(DunnageLinkPartOption? option)
    {
        if (option is null)
        {
            return;
        }

        SelectedSource = _allParts.FirstOrDefault(part => part.PartId == option.PartId) ?? option;

        _suppressSourceTextChange = true;
        try
        {
            SourceSearchText = SelectedSource.DisplayText;
        }
        finally
        {
            _suppressSourceTextChange = false;
        }

        SourceSuggestions.Clear();
    }

    /// <summary>
    /// Takes the answer to the picker's query. An exact name is chosen outright; otherwise a query that narrows
    /// the catalogue to one part chooses it, and a query that leaves several leaves the choice open.
    /// </summary>
    public void SubmitSourceQuery(string? queryText)
    {
        var text = queryText?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return;
        }

        var exact = _allParts.FirstOrDefault(part =>
            string.Equals(part.DisplayText, text, StringComparison.OrdinalIgnoreCase)
            || string.Equals(part.Name, text, StringComparison.OrdinalIgnoreCase)
            || string.Equals(part.PartNumber, text, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            SelectSource(exact);
            return;
        }

        var matches = _allParts.Where(part => MatchesFilter(part, text)).Take(2).ToArray();
        if (matches.Length == 1)
        {
            SelectSource(matches[0]);
        }
    }

    /// <summary>Creates or removes the one-way link the reader asked for by ticking or clearing a part's box.</summary>
    public async Task SetLinkAsync(DunnageLinkCandidateRow row, bool linked)
    {
        ArgumentNullException.ThrowIfNull(row);

        var source = SelectedSource;
        if (source is null || !CanManageLinks || IsBusy)
        {
            row.SetIsLinkedQuietly(!linked);
            return;
        }

        IsBusy = true;
        try
        {
            SetupSelectionResult result;
            if (linked)
            {
                result = await _linkService
                    .AddLinkAsync(source.PartId, row.PartId, CancellationToken.None)
                    .ConfigureAwait(true);
            }
            else
            {
                var existing = FindLink(source.PartId, row.PartId);
                if (existing is null)
                {
                    row.SetIsLinkedQuietly(false);
                    StatusMessage = "That part is not linked to this one.";
                    return;
                }

                result = await _linkService
                    .RemoveLinkAsync(existing.Id, CancellationToken.None)
                    .ConfigureAwait(true);
            }

            StatusMessage = result.Message;
            if (result.Success)
            {
                await ReloadLinksAsync().ConfigureAwait(true);
            }
            else
            {
                row.SetIsLinkedQuietly(!linked);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("DunnagePartLinks", ex, $"Changing the dunnage part link to {row.PartId} failed.");
            row.SetIsLinkedQuietly(!linked);
            StatusMessage = "The link could not be saved. Try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private async Task RemoveLinkAsync(SetupDunnagePartLink? link)
    {
        if (link is null)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _linkService
                .RemoveLinkAsync(link.Id, CancellationToken.None)
                .ConfigureAwait(true);

            StatusMessage = result.Message;
            if (result.Success)
            {
                await ReloadLinksAsync().ConfigureAwait(true);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("DunnagePartLinks", ex, $"Removing the dunnage part link {link.Id} failed.");
            StatusMessage = "The link could not be removed. Try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OnCandidatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not DunnageLinkCandidateRow row
            || e.PropertyName != nameof(DunnageLinkCandidateRow.IsLinked)
            || row.IsLinkChangeSuppressed)
        {
            return;
        }

        PendingChange = SetLinkAsync(row, row.IsLinked);
    }

    private async Task ReloadLinksAsync()
    {
        _links = await _linkService.GetLinksAsync(CancellationToken.None).ConfigureAwait(true);
        RefreshFromLinks();
    }

    private void ApplyFilter()
    {
        RebuildCandidates();
        RefreshFromLinks();
        OnPropertyChanged(nameof(HasSelectedSource));
    }

    private void RebuildCandidates()
    {
        foreach (var existing in Candidates)
        {
            existing.PropertyChanged -= OnCandidatePropertyChanged;
        }

        Candidates.Clear();

        var source = SelectedSource;
        if (source is not null)
        {
            foreach (var part in _allParts.Where(part => part.PartId != source.PartId && MatchesFilter(part, FilterText)))
            {
                var row = new DunnageLinkCandidateRow(part, FindLink(source.PartId, part.PartId) is not null);
                row.PropertyChanged += OnCandidatePropertyChanged;
                Candidates.Add(row);
            }
        }

        OnPropertyChanged(nameof(HasCandidates));
    }

    private void RefreshFromLinks()
    {
        var source = SelectedSource;
        var linkedIds = source is null
            ? new HashSet<int>()
            : _links
                .Where(link => link.SourceDunnagePartId == source.PartId)
                .Select(link => link.LinkedDunnagePartId)
                .ToHashSet();

        foreach (var row in Candidates)
        {
            row.SetIsLinkedQuietly(linkedIds.Contains(row.PartId));
        }

        LinkedParts.Clear();
        if (source is not null)
        {
            foreach (var link in _links
                         .Where(link => link.SourceDunnagePartId == source.PartId)
                         .OrderBy(link => link.LinkedDisplayName, StringComparer.OrdinalIgnoreCase))
            {
                LinkedParts.Add(link);
            }
        }

        OnPropertyChanged(nameof(HasLinkedParts));
        OnPropertyChanged(nameof(CandidatesSummary));
        OnPropertyChanged(nameof(LinkedPartsHeader));
        OnPropertyChanged(nameof(RelationshipSummary));
    }

    private SetupDunnagePartLink? FindLink(int sourceDunnagePartId, int linkedDunnagePartId) =>
        _links.FirstOrDefault(link => link.SourceDunnagePartId == sourceDunnagePartId
            && link.LinkedDunnagePartId == linkedDunnagePartId);

    private void ReplaceParts(IReadOnlyList<DunnageCataloguePart> parts)
    {
        _allParts = parts
            .Where(part => part.WaitlistItem)
            .Select(part => (Part: part, Parsed: int.TryParse(part.Id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var partId) ? partId : 0))
            .Where(item => item.Parsed > 0 && !string.IsNullOrWhiteSpace(PartDisplayName(item.Part)))
            .Select(item => new DunnageLinkPartOption(
                item.Parsed,
                PartDisplayName(item.Part),
                item.Part.DunnageTypeName?.Trim() ?? string.Empty,
                item.Part.PartNumber?.Trim() ?? string.Empty))
            .OrderBy(part => part.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(part => part.Category, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string PartDisplayName(DunnageCataloguePart part)
    {
        if (!string.IsNullOrWhiteSpace(part.WaitlistName))
        {
            return part.WaitlistName.Trim();
        }

        if (!string.IsNullOrWhiteSpace(part.DisplayName))
        {
            return part.DisplayName.Trim();
        }

        return part.PartNumber?.Trim() ?? string.Empty;
    }

    /// <summary>
    /// Whether every word typed appears somewhere in the part's name, part number or category, ignoring case,
    /// spaces and punctuation, so "skids" narrows to the Pallets / Skids category and "40x48" finds "40 x 48".
    /// </summary>
    private static bool MatchesFilter(DunnageLinkPartOption part, string? filterText)
    {
        var tokens = (filterText ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(NormalizeForSearch)
            .Where(token => token.Length > 0)
            .ToArray();

        if (tokens.Length == 0)
        {
            return true;
        }

        var haystack = NormalizeForSearch($"{part.Name} {part.Category} {part.PartNumber}");
        return tokens.All(token => haystack.Contains(token, StringComparison.Ordinal));
    }

    private static string NormalizeForSearch(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(char.ToLowerInvariant(character));
            }
        }

        return builder.ToString();
    }
}
