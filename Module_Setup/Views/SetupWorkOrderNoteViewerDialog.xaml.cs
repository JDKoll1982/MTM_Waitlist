using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.ViewModels;
using MTM_Waitlist.Module_Shared.Dialogs;

namespace MTM_Waitlist.Module_Setup.Views;

/// <summary>
/// Shows one dunnage candidate's notes: the work order notes in one card and the operation notes in a card below
/// it, with the text the suggestion was derived from highlighted.
/// </summary>
public sealed partial class SetupWorkOrderNoteViewerDialog : UserControl
{
    private static readonly SolidColorBrush s_highlightBackground = new(ColorHelper.FromArgb(0xFF, 0xFF, 0xE4, 0x7A));
    private static readonly SolidColorBrush s_highlightForeground = new(ColorHelper.FromArgb(0xFF, 0x1F, 0x1F, 0x1F));

    public SetupWorkOrderNoteViewerDialog(SetupWorkOrderNoteViewerDialogViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = ViewModel;

        MinWidth = DialogSizing.MinWidth;
        Width = DialogSizing.MaxWidth;
        MaxHeight = DialogSizing.MaxBodyHeight;
    }

    public SetupWorkOrderNoteViewerDialogViewModel ViewModel { get; }

    public async Task ShowWindowedAsync(
        Window owner,
        string normalizedWorkOrder,
        string sequenceNumber,
        SetupDunnageNoteCandidate candidate,
        IReadOnlyList<SetupWorkOrderNote> notes)
    {
        ViewModel.Initialize(normalizedWorkOrder, sequenceNumber, candidate, notes);
        RenderNotes();

        // A view-only surface: the Close button is the only way out, so no affirmative button is supplied.
        await WindowedDialogHost.ShowAsync(owner, ViewModel.TitleText, this, null, ViewModel.CloseText, MessageDialogButton.Cancel);
    }

    private void RenderNotes()
    {
        RenderBlocks(WorkOrderNotesHost, ViewModel.WorkOrderNotes);
        RenderBlocks(OperationNotesHost, ViewModel.OperationNotes);
    }

    private static void RenderBlocks(StackPanel host, IEnumerable<SetupWorkOrderNoteBlock> blocks)
    {
        host.Children.Clear();

        foreach (var block in blocks)
        {
            var textBlock = new TextBlock
            {
                Text = block.Text,
                TextWrapping = TextWrapping.Wrap,
                IsTextSelectionEnabled = true,
            };

            var ranges = FindRanges(block.Text, block.HighlightPhrases);
            if (ranges.Count > 0)
            {
                var highlighter = new TextHighlighter
                {
                    Background = s_highlightBackground,
                    Foreground = s_highlightForeground,
                };

                foreach (var (start, length) in ranges)
                {
                    highlighter.Ranges.Add(new TextRange { StartIndex = start, Length = length });
                }

                textBlock.TextHighlighters.Add(highlighter);
            }

            host.Children.Add(textBlock);
        }
    }

    /// <summary>Every occurrence of a matched phrase in the note, merged where two overlap.</summary>
    private static IReadOnlyList<(int Start, int Length)> FindRanges(string text, IReadOnlyList<string> phrases)
    {
        var ranges = new List<(int Start, int Length)>();
        if (string.IsNullOrEmpty(text) || phrases is null || phrases.Count == 0)
        {
            return ranges;
        }

        foreach (var phrase in phrases)
        {
            if (string.IsNullOrWhiteSpace(phrase))
            {
                continue;
            }

            var trimmed = phrase.Trim();
            var index = text.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase);
            while (index >= 0)
            {
                ranges.Add((index, trimmed.Length));
                index = text.IndexOf(trimmed, index + 1, StringComparison.OrdinalIgnoreCase);
            }
        }

        var merged = new List<(int Start, int Length)>();
        foreach (var range in ranges.OrderBy(item => item.Start).ThenBy(item => item.Length))
        {
            if (merged.Count > 0 && range.Start <= merged[^1].Start + merged[^1].Length)
            {
                var last = merged[^1];
                var end = Math.Max(last.Start + last.Length, range.Start + range.Length);
                merged[^1] = (last.Start, end - last.Start);
            }
            else
            {
                merged.Add(range);
            }
        }

        return merged;
    }
}
