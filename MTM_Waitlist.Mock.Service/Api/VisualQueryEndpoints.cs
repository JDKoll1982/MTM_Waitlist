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
/// <b>The surface is switchable off.</b> A host that must not answer it sets <c>MTM_WIP_QUERY_SURFACE=off</c>
/// and the group is never mapped, so a request reaches a 404 rather than a disabled handler. The switch is an
/// environment variable rather than a service setting on purpose: it belongs to the host's deployment, not to
/// the waitlist's configuration model, and it therefore cannot appear in the waitlist's settings UI.
/// </para>
/// </remarks>
public static class VisualQueryEndpoints
{
    /// <summary>The environment variable that disables the whole surface.</summary>
    public const string EnabledEnvironmentVariable = "MTM_WIP_QUERY_SURFACE";

    /// <summary>The values that turn the surface off. Anything else, including nonsense, leaves it on.</summary>
    private static readonly string[] s_disablingValues = ["off", "false", "0", "no"];

    /// <summary>
    /// Whether this host should answer the surface.
    /// </summary>
    /// <remarks>
    /// Only an explicit disabling value turns it off. Absent, empty or unparsable means enabled, because the
    /// surface exists to serve a caller and a typo in a deployment switch should not silently remove it — an
    /// operator who wrote <c>MTM_WIP_QUERY_SURFACE=FALSE</c> meant off, and one who wrote <c>of</c> is better
    /// served by the surface still answering than by silence.
    /// </remarks>
    /// <param name="value">The raw setting, usually from the environment.</param>
    /// <returns><see langword="true"/> unless the value explicitly disables it.</returns>
    public static bool IsEnabled(string? value) =>
        !(value is { } raw && s_disablingValues.Contains(raw.Trim(), StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// Maps the connection test, the identifier values, the table-shaped reads and the two typed reads.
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
            VisualQueryFixtures.Values.TryGetValue(kind, out string[]? values)
                ? Results.Json(new VisualQueryContracts.ValuesPayload(kind, values))
                : NotFound("values", kind));

        group.MapGet("/table/{shape}", (string shape) =>
            VisualQueryFixtures.Tables.TryGetValue(shape, out VisualQueryContracts.TablePayload? table)
                ? Results.Json(table)
                : NotFound("table", shape));

        group.MapGet("/coil-flatstock", () => Results.Json(VisualQueryFixtures.CoilFlatstock));

        group.MapGet("/receiving-analytics", () => Results.Json(VisualQueryFixtures.ReceivingAnalytics));

        return app;
    }

    /// <summary>Answers an unknown shape or family.</summary>
    /// <param name="surface">Which surface was asked.</param>
    /// <param name="name">What was asked for.</param>
    /// <returns>A 404 carrying the service's existing error payload shape.</returns>
    private static IResult NotFound(string surface, string name) =>
        Results.Json(
            new ServiceApiContracts.ApiErrorPayload(
                "unknownShape",
                $"'{name}' is not a {surface} shape this surface answers."),
            statusCode: StatusCodes.Status404NotFound);
}
