using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace MTM_Waitlist.Mock.Service.Api;

/// <summary>
/// Maps the read-only query surface the MTM WIP application uses when it has no live Infor Visual
/// connection.
/// </summary>
/// <remarks>
/// <para>
/// <b>Additive only.</b> The routes live in their own <c>/api/visual</c> group, in this file, and depend on
/// nothing the waitlist's routes use beyond the authorization the host already applies to every route. No
/// existing route, payload, service or table is touched — the waitlist's own queries never cross this
/// surface, which is the whole reason it is a separate group rather than extra routes under <c>/api</c>.
/// </para>
/// <para>
/// <b>Values are fixtures, not data.</b> They exist so a caller with no Visual connection can exercise its
/// own screens; they are obviously fake by construction, so nothing can mistake a mock identifier for a
/// real part, die or warehouse. Filling them from the mirrored cache is a later change, and it will be
/// visible as a change to <see cref="ValuesFor"/> alone.
/// </para>
/// </remarks>
public static class VisualQueryEndpoints
{
    private static readonly Dictionary<string, string[]> s_values = new(StringComparer.OrdinalIgnoreCase)
    {
        ["warehouse-ids"] = ["MOCK-WH-01", "MOCK-WH-02"],
        ["location-ids"] = ["MOCK-LOC-A1", "MOCK-LOC-B1", "MOCK-LOC-B2"],
        ["part-ids"] = ["MOCK-1001", "MOCK-1002", "MOCK-1003"],
        ["die-ids"] = ["MOCK-DIE-01", "MOCK-DIE-02"],
        ["coil-flatstock-part-ids"] = ["MOCK-CFS-01", "MOCK-CFS-02"],
        ["user-ids"] = ["MOCK-JDOE", "MOCK-BSMITH"],
        ["analytics-users"] = ["MOCK-JDOE", "MOCK-BSMITH", "MOCK-MJONES"],
        ["work-orders"] = ["MOCK-WO-0001", "MOCK-WO-0002"],
        ["purchase-orders"] = ["MOCK-PO-0001"],
        ["customer-orders"] = ["MOCK-SO-0001"],
    };

    /// <summary>
    /// Maps the connection test and the identifier-value routes.
    /// </summary>
    /// <param name="app">The application to map onto.</param>
    /// <returns>The same application, for chaining.</returns>
    public static IApplicationBuilder MapVisualQueryApi(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var endpoints = app as IEndpointRouteBuilder
            ?? throw new ArgumentException("The application must support endpoint routing.", nameof(app));

        // Grouped and authorized exactly as /api is: a route added here cannot become anonymous later.
        var group = endpoints
            .MapGroup("/api/visual")
            .RequireAuthorization()
            .WithTags("MTM WIP query surface");

        group.MapGet("/connection", () => Results.Json(
            new VisualQueryContracts.ConnectionPayload(Reachable: true, Source: "mock")));

        group.MapGet("/values/{kind}", (string kind) =>
            ValuesFor(kind) is { } values
                ? Results.Json(new VisualQueryContracts.ValuesPayload(kind, values))
                : Results.Json(
                    new ServiceApiContracts.ApiErrorPayload(
                        "unknownKind",
                        $"'{kind}' is not a value family this surface answers."),
                    statusCode: StatusCodes.Status404NotFound));

        return app;
    }

    /// <summary>Returns the fixture values for a family, or <see langword="null"/> when it is unknown.</summary>
    /// <param name="kind">The value family asked for.</param>
    /// <returns>The values, or <see langword="null"/>.</returns>
    private static string[]? ValuesFor(string kind) =>
        s_values.TryGetValue(kind, out string[]? values) ? values : null;
}
