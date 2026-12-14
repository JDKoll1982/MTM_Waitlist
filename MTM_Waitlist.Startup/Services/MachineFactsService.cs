using System.Net.NetworkInformation;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Core.Services;

namespace MTM_Waitlist.Module_Startup.Services;

/// <summary>
/// The machine facts contract's implementation: this machine's own identity, and its registry row.
/// </summary>
/// <remarks>
/// <para>
/// <b>The hostname and the hardware address are read from the machine itself</b>, not from the store, because
/// they are the facts the machine presents for matching. The registry row is then read from the store by name
/// through <c>sp_core_computers_registry_lookup_by_name_get</c>, and that row is accepted only when the address
/// it holds equals the one read from this machine, so the name-and-address pair is still what identifies it.
/// </para>
/// <para>
/// <b>An unreadable hardware identity is admitted (FR-015).</b> When no usable address can be read,
/// <see cref="MacAddress"/> is <c>null</c>, <see cref="HardwareIdentityReadable"/> is false, and no registry
/// read is attempted — a fact that could not be read is not a failed check, so the gate reports it could not be
/// performed rather than refusing the machine.
/// </para>
/// <para>
/// <b>Read-only, with one writer.</b> <see cref="RefreshAsync"/> and <see cref="Apply"/> are for the launch
/// pipeline. Consumers depend on <see cref="IMachineFacts"/>, which has no setter, and a component that must
/// change the machine's configuration calls <c>MachineConfigurationService</c>.
/// </para>
/// </remarks>
public sealed class MachineFactsService : IMachineFacts
{
    /// <summary>The store read that resolves one machine by name, before its hardware address confirms it.</summary>
    private const string LookupByNameProcedure = "sp_core_computers_registry_lookup_by_name_get";

    private readonly IMySqlHelperServer _mySqlHelperServer;
    private readonly string _hostname;
    private readonly IReadOnlyList<string> _macAddresses;

    private ComputerRecord? _registeredComputer;

    public MachineFactsService(IMySqlHelperServer mySqlHelperServer)
    {
        _mySqlHelperServer = mySqlHelperServer ?? throw new ArgumentNullException(nameof(mySqlHelperServer));
        _hostname = Environment.MachineName.Trim();
        _macAddresses = ReadHardwareAddresses();
    }

    /// <summary>
    /// Creates the service over explicit machine facts, so a test can present the adapters a real machine holds.
    /// </summary>
    internal MachineFactsService(
        IMySqlHelperServer mySqlHelperServer,
        IReadOnlyList<string> macAddresses,
        string? hostname = null)
    {
        _mySqlHelperServer = mySqlHelperServer ?? throw new ArgumentNullException(nameof(mySqlHelperServer));
        _hostname = (hostname ?? Environment.MachineName).Trim();
        _macAddresses = macAddresses ?? [];
    }

    /// <inheritdoc />
    public string Hostname => _hostname;

    /// <inheritdoc />
    public string? MacAddress => _macAddresses.Count > 0 ? _macAddresses[0] : null;

    /// <summary>Every address this machine presents, in the order they are preferred for its identity.</summary>
    /// <remarks>
    /// A machine can present more than one address — a Hyper-V or WSL adapter is operational on the same machine
    /// as its physical one — so the registry read accepts any of them rather than only the preferred one.
    /// </remarks>
    internal IReadOnlyList<string> MacAddresses => _macAddresses;

    /// <inheritdoc />
    public ComputerRecord? RegisteredComputer => _registeredComputer;

    /// <inheritdoc />
    public bool IsRegistered => _registeredComputer?.IsRegistered == true;

    /// <inheritdoc />
    public bool HardwareIdentityReadable => _macAddresses.Count > 0;

    /// <summary>
    /// Reads this machine's registry row and keeps it. Called by the launch pipeline's machine check; nothing
    /// else writes here.
    /// </summary>
    /// <param name="cancellationToken">Cancels the store read.</param>
    /// <returns><see langword="true"/> when a registered row was found.</returns>
    public async Task<bool> RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (!HardwareIdentityReadable)
        {
            // No usable hardware address means the identity read cannot be performed at all. Nothing is
            // attempted, because a read would only be a guess, and the machine is admitted on the unreadable
            // fact rather than refused for it (FR-015).
            _registeredComputer = null;
            return false;
        }

        var rows = await _mySqlHelperServer
            .ExecuteStoredProcedureQueryAsync(
                LookupByNameProcedure,
                new Dictionary<string, object?>
                {
                    ["p_name"] = _hostname,
                },
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken)
            .ConfigureAwait(false);

        var row = Map(rows.FirstOrDefault());

        // The name resolves the candidate and one of this machine's own hardware addresses confirms it. A row
        // holding an address this machine does not present is another machine that happens to share a name, so
        // it is not this machine's record. Every address is considered because a machine with a virtual adapter
        // reports that adapter first and its physical address still identifies it.
        _registeredComputer = row is not null
            && _macAddresses.Any(address => string.Equals(row.MacAddressNormalized, address, StringComparison.OrdinalIgnoreCase))
            ? row
            : null;

        return IsRegistered;
    }

    /// <summary>
    /// Applies the registry row the pipeline resolved. The launch pipeline is the only caller.
    /// </summary>
    /// <param name="registeredComputer">The row, or <c>null</c> when this machine is not registered.</param>
    public void Apply(ComputerRecord? registeredComputer) => _registeredComputer = registeredComputer;

    /// <summary>
    /// Every hardware address this machine presents, normalised to the form the store holds them in: lower case,
    /// hyphen separated, one two-character group per byte, with a physical adapter preferred over a virtual one.
    /// </summary>
    /// <remarks>
    /// A Hyper-V, WSL, Docker, VPN or other virtual adapter is operational on the same machine as its physical
    /// adapter, and enumeration order puts it first on some builds. Skipping virtual adapters entirely would leave
    /// a machine that has only one with no identity at all, so they are ordered after the physical ones instead of
    /// dropped. A tunnel or loopback adapter is skipped because its address is not this machine's hardware
    /// identity; an adapter with no address at all is skipped because it presents nothing to match on.
    /// </remarks>
    private static IReadOnlyList<string> ReadHardwareAddresses()
    {
        var candidates = new List<(string Address, bool IsVirtual)>();

        try
        {
            foreach (var networkInterface in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (networkInterface.OperationalStatus != OperationalStatus.Up
                    || networkInterface.NetworkInterfaceType is NetworkInterfaceType.Loopback
                        or NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                var address = networkInterface.GetPhysicalAddress();

                if (address is null || address.GetAddressBytes().Length != 6)
                {
                    continue;
                }

                candidates.Add((
                    Normalize(address.GetAddressBytes()),
                    IsVirtualAdapter(networkInterface.Name, networkInterface.Description)));
            }
        }
        catch (NetworkInformationException)
        {
            // No adapter could be enumerated at all, which is exactly the "could not be read" case rather than
            // an error worth stopping a launch for.
            return [];
        }

        return OrderAddresses(candidates);
    }

    /// <summary>
    /// Puts physical adapters before virtual ones and keeps one entry per address.
    /// </summary>
    internal static IReadOnlyList<string> OrderAddresses(IEnumerable<(string Address, bool IsVirtual)> candidates)
        => candidates
            .OrderBy(candidate => candidate.IsVirtual ? 1 : 0)
            .Select(candidate => candidate.Address)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>
    /// Whether an adapter's own name and description identify it as a virtual one.
    /// </summary>
    /// <remarks>
    /// <see cref="NetworkInterfaceType"/> reports a Hyper-V virtual adapter as <c>Ethernet</c>, so the type alone
    /// cannot tell the two apart. The description is the fact Windows exposes, and these are the adapters this
    /// plant's machines are known to carry.
    /// </remarks>
    internal static bool IsVirtualAdapter(string name, string description)
    {
        var text = $"{name} {description}";

        string[] markers =
        [
            "hyper-v",
            "virtual",
            "vmware",
            "vmnet",
            "virtualbox",
            "docker",
            "wsl",
            "vpn",
            "tap-windows",
            "tap adapter",
            "wireguard",
            "tailscale",
            "zerotier",
            "bluetooth",
            "wan miniport",
            "npcap",
            "loopback",
            "pseudo-interface",
        ];

        return markers.Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static string Normalize(byte[] bytes) =>
        string.Join('-', bytes.Select(value => value.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));

    private static ComputerRecord? Map(IReadOnlyDictionary<string, object?>? row)
    {
        if (row is null)
        {
            return null;
        }

        return new ComputerRecord
        {
            Id = ReadInt64(row, "id"),
            ComputerName = ReadString(row, "computer_name"),
            DisplayName = ReadString(row, "display_name"),
            Location = ReadString(row, "location"),
            MacAddressNormalized = ReadString(row, "mac_address_normalized"),
            IsRegistered = ReadInt64(row, "is_registered") == 1,
        };
    }

    private static string ReadString(IReadOnlyDictionary<string, object?> row, string key)
    {
        if (!row.TryGetValue(key, out var value) || value is null)
        {
            return string.Empty;
        }

        return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
    }

    private static long ReadInt64(IReadOnlyDictionary<string, object?> row, string key)
    {
        if (!row.TryGetValue(key, out var value) || value is null)
        {
            return 0;
        }

        // TINYINT(1)/BIT columns are surfaced by the MySQL driver as a bool, and Convert.ToInt64 on a bool
        // throws InvalidCastException, so the type is guarded BEFORE converting rather than caught afterwards.
        if (value is bool boolValue)
        {
            return boolValue ? 1 : 0;
        }

        if (value is long longValue)
        {
            return longValue;
        }

        try
        {
            return Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
        {
            return 0;
        }
    }
}
