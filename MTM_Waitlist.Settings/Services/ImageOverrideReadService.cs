using Microsoft.Extensions.Logging;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Shared.Helpers;

namespace MTM_Waitlist.Module_Settings.Services;

/// <summary>
/// Implementation of IImageOverrideReadService.
/// Reads image location overrides from the config_images_locations table using MySqlHelperServer.
/// Provides comprehensive error handling, validation, and logging.
/// Thread-safe for concurrent access to the database.
/// </summary>
public sealed class ImageOverrideReadService : IImageOverrideReadService
{
    private readonly IMySqlHelperServer _mySqlHelperServer;
    private readonly ILogger<ImageOverrideReadService> _logger;
    // Valid scope values. The request-type and subtype scopes retired with the vocabulary (FR-023); what remains
    // is the Item, its Category family, the work center, and the two part scopes this feature adds. The part
    // scopes are spelled by PartPictureLayout rather than copied here, because the same four strings decide the
    // folder a picture lives in and the two must not drift apart.
    private static readonly HashSet<string> s_validScopes = new(StringComparer.OrdinalIgnoreCase)
    {
        "request_item",
        "request_category",
        "work_center",
        PartPictureLayout.VisualPartScope,
        PartPictureLayout.WipPartScope,
    };

    // Stored procedure names. Constitution III keeps every SQL statement in Database/StoredProcedures, so the
    // statement text lives in the artifact's create.sql and only the name appears here.
    private const string GetProcedure = "sp_config_images_locations_get";
    private const string GetByScopeProcedure = "sp_config_images_locations_get_by_scope";
    private const string CountActiveProcedure = "sp_config_images_locations_count_active_get";
    private const string CountByScopeProcedure = "sp_config_images_locations_count_by_scope_get";
    private const string GetAllProcedure = "sp_config_images_locations_get_all";
    private const string GetByPublicIdProcedure = "sp_config_images_locations_get_by_public_id";
    private const string RecentProcedure = "sp_config_images_locations_recent_get";
    private const string WorkCenterExistsProcedure = "sp_setup_work_centers_exists_get";

    /// <summary>
    /// Initializes a new ImageOverrideReadService.
    /// Dependencies must be provided; null dependencies throw ArgumentNullException.
    /// </summary>
    /// <param name="mySqlHelperServer">Service for executing SQL queries</param>
    /// <param name="logger">Logger for diagnostics and error logging</param>
    /// <exception cref="ArgumentNullException">If any dependency is null</exception>
    public ImageOverrideReadService(
        IMySqlHelperServer mySqlHelperServer,
        ILogger<ImageOverrideReadService> logger)
    {
        _mySqlHelperServer = mySqlHelperServer ?? throw new ArgumentNullException(nameof(mySqlHelperServer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task<ImageOverride?> GetOverrideAsync(string scope, string scopeItemId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(scope))
        {
            throw new ArgumentNullException(nameof(scope), "Scope cannot be null or empty");
        }

        if (string.IsNullOrWhiteSpace(scopeItemId))
        {
            throw new ArgumentNullException(nameof(scopeItemId), "Scope item ID cannot be null or empty");
        }

        if (!s_validScopes.Contains(scope))
        {
            throw new ArgumentException(
                $"Invalid scope '{scope}'. Must be one of: {string.Join(", ", s_validScopes)}", 
                nameof(scope));
        }

        try
        {
            _logger.LogDebug("Loading override: scope={Scope}, scopeItemId={ScopeItemId}", scope, scopeItemId);

            var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
                GetProcedure,
                new Dictionary<string, object?>
                {
                    ["p_scope"] = scope,
                    ["p_scope_item_id"] = scopeItemId
                },
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken).ConfigureAwait(false);

            if (rows.Count == 0)
            {
                _logger.LogDebug("No active override found: scope={Scope}, scopeItemId={ScopeItemId}", scope, scopeItemId);
                return null;
            }

            var resolvedOverride = ParseImageOverride(rows[0]);
            _logger.LogDebug("Retrieved override: {PublicId}, path={ImagePath}", resolvedOverride.PublicId, resolvedOverride.ImagePath);
            return resolvedOverride;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Override query was cancelled: scope={Scope}, scopeItemId={ScopeItemId}", scope, scopeItemId);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get override: scope={Scope}, scopeItemId={ScopeItemId}", scope, scopeItemId);
            throw new InvalidOperationException(
                $"Failed to query image override for scope '{scope}' and item '{scopeItemId}'", ex);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ImageOverride>> GetOverridesByScopeAsync(string scope, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(scope))
        {
            throw new ArgumentNullException(nameof(scope), "Scope cannot be null or empty");
        }

        if (!s_validScopes.Contains(scope))
        {
            throw new ArgumentException(
                $"Invalid scope '{scope}'. Must be one of: {string.Join(", ", s_validScopes)}",
                nameof(scope));
        }

        try
        {
            _logger.LogDebug("Loading all overrides for scope: {Scope}", scope);

            var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
                GetByScopeProcedure,
                new Dictionary<string, object?>
                {
                    ["p_scope"] = scope
                },
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken).ConfigureAwait(false);

            var overrides = rows.Select(ParseImageOverride).ToList();
            _logger.LogDebug("Retrieved {Count} active overrides for scope {Scope}", overrides.Count, scope);
            return overrides;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Override query was cancelled for scope {Scope}", scope);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get overrides for scope {Scope}", scope);
            throw new InvalidOperationException($"Failed to query overrides for scope '{scope}'", ex);
        }
    }

    /// <inheritdoc />
    public async Task<bool> HasOverrideAsync(string scope, string scopeItemId, CancellationToken cancellationToken = default)
    {
        var @override = await GetOverrideAsync(scope, scopeItemId, cancellationToken).ConfigureAwait(false);
        return @override != null;
    }

    /// <inheritdoc />
    public async Task<int> CountAllActiveOverridesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Counting all active overrides");

            var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
                CountActiveProcedure,
                new Dictionary<string, object?>(),
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken).ConfigureAwait(false);

            var count = GetInt32(rows.FirstOrDefault(), "count");
            _logger.LogDebug("Active override count: {Count}", count);
            return count;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Count query was cancelled");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to count active overrides");
            throw new InvalidOperationException("Failed to count active overrides", ex);
        }
    }

    /// <inheritdoc />
    public async Task<int> CountActiveOverridesByScopeAsync(string scope, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(scope))
        {
            throw new ArgumentNullException(nameof(scope), "Scope cannot be null or empty");
        }

        if (!s_validScopes.Contains(scope))
        {
            throw new ArgumentException(
                $"Invalid scope '{scope}'. Must be one of: {string.Join(", ", s_validScopes)}",
                nameof(scope));
        }

        try
        {
            _logger.LogDebug("Counting active overrides for scope {Scope}", scope);

            var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
                CountByScopeProcedure,
                new Dictionary<string, object?>
                {
                    ["p_scope"] = scope
                },
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken).ConfigureAwait(false);

            var count = GetInt32(rows.FirstOrDefault(), "count");
            _logger.LogDebug("Active override count for scope {Scope}: {Count}", scope, count);
            return count;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Count query was cancelled for scope {Scope}", scope);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to count overrides for scope {Scope}", scope);
            throw new InvalidOperationException($"Failed to count overrides for scope '{scope}'", ex);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ImageOverride>> DetectOrphanedOverridesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Detecting orphaned overrides");

            // Get all active overrides
            var allRows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
                GetAllProcedure,
                new Dictionary<string, object?>(),
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken).ConfigureAwait(false);

            var orphaned = new List<ImageOverride>();

            foreach (var row in allRows)
            {
                var scope = GetValue(row, "scope");
                var scopeItemId = GetValue(row, "scope_item_id");

                if (!await ValidateScopeItemExistsAsync(scope, scopeItemId, cancellationToken))
                {
                    orphaned.Add(ParseImageOverride(row));
                    _logger.LogWarning("Detected orphaned override: scope={Scope}, scopeItemId={ScopeItemId}", scope, scopeItemId);
                }
            }

            _logger.LogInformation("Detected {Count} orphaned overrides", orphaned.Count);
            return orphaned;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Orphan detection was cancelled");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to detect orphaned overrides");
            throw new InvalidOperationException("Failed to detect orphaned overrides", ex);
        }
    }

    /// <inheritdoc />
    public async Task<ImageOverride?> GetOverrideByPublicIdAsync(string publicId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(publicId))
        {
            throw new ArgumentNullException(nameof(publicId), "Public ID cannot be null or empty");
        }

        try
        {
            _logger.LogDebug("Loading override by public ID: {PublicId}", publicId);

            var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
                GetByPublicIdProcedure,
                new Dictionary<string, object?>
                {
                    ["p_public_id"] = publicId
                },
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken).ConfigureAwait(false);

            if (rows.Count == 0)
            {
                _logger.LogDebug("No active override found with public ID: {PublicId}", publicId);
                return null;
            }

            return ParseImageOverride(rows[0]);
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Override query was cancelled for public ID {PublicId}", publicId);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get override by public ID {PublicId}", publicId);
            throw new InvalidOperationException($"Failed to query override with public ID '{publicId}'", ex);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ImageOverride>> GetRecentlyUpdatedOverridesAsync(int maxRecordCount = 100, CancellationToken cancellationToken = default)
    {
        if (maxRecordCount < 1)
        {
            throw new ArgumentException("Record count must be at least 1", nameof(maxRecordCount));
        }

        try
        {
            _logger.LogDebug("Loading recently updated overrides (max {Count})", maxRecordCount);

            // The row cap is a bound parameter here, not interpolated text: the procedure clamps it and binds it
            // through a local variable, which is what replaced `LIMIT {maxRecordCount}` in the inline statement.
            var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
                RecentProcedure,
                new Dictionary<string, object?>
                {
                    ["p_max_rows"] = maxRecordCount
                },
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken).ConfigureAwait(false);

            var overrides = rows.Select(ParseImageOverride).ToList();
            _logger.LogDebug("Retrieved {Count} recently updated overrides", overrides.Count);
            return overrides;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Query was cancelled while loading recently updated overrides");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get recently updated overrides");
            throw new InvalidOperationException("Failed to query recently updated overrides", ex);
        }
    }

    /// <summary>
    /// Helper method to validate that a scope item actually exists in its source table.
    /// </summary>
    private async Task<bool> ValidateScopeItemExistsAsync(string scope, string scopeItemId, CancellationToken cancellationToken)
    {
        try
        {
            return scope?.ToLowerInvariant() switch
            {
                "work_center" => await ValidateWorkCenterExistsAsync(scopeItemId, cancellationToken),

                // The Item and Category scopes are keyed by the catalog code the request is stored with, and the
                // catalog is the same list the picker offers from — so a stored override can only name an Item the
                // catalog knows. There is no second identity to validate against.
                "request_item" or "request_category" => true,
                _ => false
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to validate scope item {Scope}:{ScopeItemId}", scope, scopeItemId);
            return false;
        }
    }

    /// <summary>
    /// Validates that a work center ID exists in the database.
    /// </summary>
    private async Task<bool> ValidateWorkCenterExistsAsync(string workCenterId, CancellationToken cancellationToken)
    {
        if (!long.TryParse(workCenterId, out var id))
        {
            return false;
        }

        try
        {
            var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
                WorkCenterExistsProcedure,
                new Dictionary<string, object?> { ["p_id"] = id },
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken).ConfigureAwait(false);

            return rows.Count > 0;
        }
        catch (Exception exception)
        {
            // A work center that cannot be proved is treated as absent, so an unreadable store leaves the
            // placeholder rather than a broken picture. Reported so the reason is on record.
            _logger.LogWarning(
                exception,
                "Could not confirm that work center {WorkCenterId} exists; treating it as absent.",
                workCenterId);

            return false;
        }
    }

    /// <summary>
    /// Parses a database row into an ImageOverride object.
    /// </summary>
    private static ImageOverride ParseImageOverride(IReadOnlyDictionary<string, object?>? row)
    {
        if (row == null)
        {
            return new ImageOverride();
        }

        return new ImageOverride
        {
            RecordId = GetInt64(row, "id"),
            PublicId = GetValue(row, "public_id"),
            Scope = GetValue(row, "scope"),
            ScopeItemId = GetValue(row, "scope_item_id"),
            ImagePath = GetValue(row, "image_path"),
            IsActive = GetBoolean(row, "is_active"),
            CreatedByUserId = GetNullableInt64(row, "created_by_user_id"),
            UpdatedByUserId = GetNullableInt64(row, "updated_by_user_id"),
            CreatedUtc = GetDateTime(row, "created_utc"),
            UpdatedUtc = GetDateTime(row, "updated_utc")
        };
    }

    /// <summary>
    /// Helper methods for safely extracting values from database rows.
    /// </summary>
    private static string GetValue(IReadOnlyDictionary<string, object?>? row, string key)
    {
        if (row is null || !row.TryGetValue(key, out var value) || value is null)
        {
            return string.Empty;
        }

        return value.ToString() ?? string.Empty;
    }

    private static long GetInt64(IReadOnlyDictionary<string, object?>? row, string key)
    {
        if (row is null || !row.TryGetValue(key, out var value) || value is null)
        {
            return 0;
        }

        return TryConvertToInt64(value, out var number) ? number : 0;
    }

    private static long? GetNullableInt64(IReadOnlyDictionary<string, object?>? row, string key)
    {
        if (row is null || !row.TryGetValue(key, out var value) || value is null)
        {
            return null;
        }

        return TryConvertToInt64(value, out var number) ? number : null;
    }

    private static int GetInt32(IReadOnlyDictionary<string, object?>? row, string key)
    {
        if (row is null || !row.TryGetValue(key, out var value) || value is null)
        {
            return 0;
        }

        if (value is int intValue)
        {
            return intValue;
        }

        return TryConvertToInt64(value, out var number) ? (int)number : 0;
    }

    private static bool GetBoolean(IReadOnlyDictionary<string, object?>? row, string key)
    {
        if (row is null || !row.TryGetValue(key, out var value) || value is null)
        {
            return false;
        }

        if (value is bool boolValue)
        {
            return boolValue;
        }

        return TryConvertToInt64(value, out var number) && number != 0;
    }

    private static DateTime GetDateTime(IReadOnlyDictionary<string, object?>? row, string key)
    {
        if (row is null || !row.TryGetValue(key, out var value) || value is null)
        {
            return DateTime.UtcNow;
        }

        if (value is DateTime dateTime)
        {
            return dateTime;
        }

        if (value is string text
            && DateTime.TryParse(text, out var parsedDate))
        {
            return parsedDate;
        }

        try
        {
            return Convert.ToDateTime(value);
        }
        catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
        {
            return DateTime.UtcNow;
        }
    }

    private static bool TryConvertToInt64(object? value, out long result)
    {
        result = 0;
        if (value is null)
        {
            return false;
        }

        if (value is long longValue)
        {
            result = longValue;
            return true;
        }

        if (value is bool boolValue)
        {
            result = boolValue ? 1 : 0;
            return true;
        }

        try
        {
            result = Convert.ToInt64(value);
            return true;
        }
        catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
        {
            return false;
        }
    }
}
