using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Mock.Service.Api;
using MTM_Waitlist.Mock.Service.Models;

namespace MTM_Waitlist.Mock.Service.ViewModels;

/// <summary>
/// Backs the WIP query surface destination: what the service answers for the MTM WIP application when that
/// application has no live Infor Visual connection.
/// </summary>
/// <remarks>
/// <para>
/// <b>This surface is read-only and reports.</b> It starts no refresh, touches no store and changes no
/// setting, so opening it can never disturb the waitlist's own cache — the same rule the API group follows.
/// </para>
/// <para>
/// Every user-facing string is resolved through <c>GetLocalized()</c>, so no literal is embedded in XAML.
/// </para>
/// </remarks>
public sealed partial class ServiceWipSurfaceViewModel : ObservableObject
{
    /// <summary>Creates the view model from the surface's own fixtures.</summary>
    public ServiceWipSurfaceViewModel()
        : this(VisualQueryEndpoints.IsEnabled(
            Environment.GetEnvironmentVariable(VisualQueryEndpoints.EnabledEnvironmentVariable)))
    {
    }

    /// <summary>Creates the view model with an explicit enabled state.</summary>
    /// <param name="isEnabled">Whether this host answers the surface.</param>
    public ServiceWipSurfaceViewModel(bool isEnabled)
    {
        IsEnabled = isEnabled;

        foreach (KeyValuePair<string, string[]> family in VisualQueryFixtures.Values)
        {
            Values.Add(new WipQueryRow(
                family.Key,
                string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "Service_WipSurface.ValueCountFormat".GetLocalized(),
                    family.Value.Length)));
        }

        foreach (KeyValuePair<string, VisualQueryContracts.TablePayload> table in VisualQueryFixtures.Tables)
        {
            Tables.Add(new WipQueryRow(
                table.Key,
                string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "Service_WipSurface.TableDetailFormat".GetLocalized(),
                    table.Value.Columns.Count,
                    table.Value.Rows.Count)));
        }
    }

    /// <summary>Whether this host answers the surface.</summary>
    public bool IsEnabled { get; }

    /// <summary>Whether the disabled notice should be shown.</summary>
    public bool IsDisabled => !IsEnabled;

    /// <summary>Gets the surface title.</summary>
    public string TitleText => "Service_WipSurface.Title".GetLocalized();

    /// <summary>Gets the sentence under the title.</summary>
    public string SubtitleText => "Service_WipSurface.Subtitle".GetLocalized();

    /// <summary>Gets the notice shown when the switch disables the surface.</summary>
    public string DisabledMessageText => "Service_WipSurface.DisabledMessage".GetLocalized();

    /// <summary>Gets the header above the identifier families.</summary>
    public string ValuesHeaderText => "Service_WipSurface.ValuesHeader".GetLocalized();

    /// <summary>Gets the header above the table-shaped reads.</summary>
    public string TablesHeaderText => "Service_WipSurface.TablesHeader".GetLocalized();

    /// <summary>Gets the note explaining that every value is a fixture.</summary>
    public string FixtureNoteText => "Service_WipSurface.FixtureNote".GetLocalized();

    /// <summary>The identifier families the surface answers.</summary>
    public ObservableCollection<WipQueryRow> Values { get; } = [];

    /// <summary>The table shapes the surface answers.</summary>
    public ObservableCollection<WipQueryRow> Tables { get; } = [];
}
