using System.Text.RegularExpressions;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_Waitlist.Views;

/// <summary>
/// The page-activation gate: every page a route names must be built by the dependency-injection container, and
/// no library may hold a static service provider to build it with.
/// </summary>
/// <remarks>
/// <para>
/// <b>The rule this file used to assert, and why it changed.</b> The unified card / item picker shipped a fatal
/// crash that every other gate was blind to. <c>NewRequestItemPage</c> declared only
/// <c>public NewRequestItemPage(NewRequestItemViewModel viewModel)</c>, so choosing a Category tile raised
/// <c>STATUS_STOWED_EXCEPTION</c> (<c>0xC000027B</c>) inside the <c>ItemClick</c> handler and killed the process.
/// The audit added then required every navigable page to declare a public parameterless constructor, because
/// <c>Frame.Navigate</c> activates a page through its XAML type and the library screens had no other way to obtain
/// a view model, so they reached through <c>GenericRequestPageServices</c>, a static locator.
/// </para>
/// <para>
/// <b>The rule now.</b> The navigation service builds the page in the container and assigns it to the frame's
/// content, so a page receives its view model by constructor and the locator is gone (MOD-002, FR-029). What can
/// still kill the process is a routed page the container cannot build, so that is what this asserts: every page
/// type a route names is registered, and the navigation service resolves the type rather than handing it to the
/// frame. The property is the same one, a page that is navigated to must be constructible, and it is proved the
/// same way, by reading source, because the pages live in the WinUI application project that this headless test
/// project deliberately does not reference.
/// </para>
/// <para>
/// <b>The exemption that remains.</b> <c>ShellPage</c> and the launch surfaces are still pinned: the shell is what
/// hands the navigation service its frame, and the launch surfaces are set as the window's content by the host,
/// so none of them is ever a route.
/// </para>
/// </remarks>
[TestClass]
public sealed class PageActivationAuditTests
{
    /// <summary>The folder the composition root contributes routes and page registrations from.</summary>
    private const string RegistrationsFolder = "Services/DependencyInjection";

    /// <summary>The page types the wizard must be able to activate, in the order the flow visits them.</summary>
    private static readonly string[] s_newRequestWizardPages =
    [
        "NewRequestWorkCenterPage",
        "NewRequestJobTypePage",
        "NewRequestItemPage",
        "NewRequestDetailsPage",
        "NewRequestSummaryPage",
        "NewRequestResultPage",
    ];

    /// <summary>Page types that are never routes, and why.</summary>
    private static readonly string[] s_pagesConstructedWithDependencies =
    [
        // The shell host. It is constructed with its view model and is never navigated to; it is the thing
        // that hands NavigationService its frame.
        "ShellPage",
    ];

    /// <summary>
    /// The launch surfaces: pages the host constructs with what they need and sets as the one window's content.
    /// </summary>
    /// <remarks>
    /// A launch surface is never a route, so the container never has to build one: the host resolves the state
    /// each of them drives and hands it over. The set is pinned like the exemption above, so a fifth surface, or
    /// a stage that quietly became routable, has to be reviewed here rather than pass unnoticed.
    /// </remarks>
    private static readonly string[] s_launchStagePages =
    [
        "SplashPage",
        "SignInPage",
        "MachineSetupPage",
        "ConnectionSetupPage",
        "BlockedStatePage",
    ];

    /// <summary>Matches a view class declaration and captures its name and base-type list.</summary>
    private static readonly Regex s_classDeclaration = new(
        @"\bclass\s+(?<name>\w+)\s*:\s*(?<bases>[^\r\n{]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Matches a route registration and captures the page type it names.</summary>
    private static readonly Regex s_routeRegistration = new(
        @"\.Configure<[^,<>]+,\s*(?<page>[\w\.]+)>",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Matches a page type registered with the container and captures its name.</summary>
    private static readonly Regex s_pageRegistration = new(
        @"AddTransient<(?<page>[\w\.]+)>\(",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    [TestMethod]
    public void Audit_PageActivationAuditTests_EveryRoutedPage_IsRegisteredInTheContainer()
    {
        var repositoryRoot = RepositoryPatternScan.FindRepositoryRoot();
        var routed = RoutePageTypes(repositoryRoot);
        var registered = RegisteredPageTypes(repositoryRoot);

        Assert.IsTrue(routed.Count > 0, "no route was found, so this audit is reading the wrong files");

        var unbuildable = routed
            .Where(page => !registered.Contains(page))
            .OrderBy(page => page, StringComparer.Ordinal)
            .ToList();

        Assert.AreEqual(
            0,
            unbuildable.Count,
            "These page types are named by a route but are not registered with the container, so navigating to "
                + "them throws and the process dies with STATUS_STOWED_EXCEPTION. Register each one with "
                + "AddTransient, or remove its route: "
                + string.Join(", ", unbuildable));
    }

    [TestMethod]
    public void Audit_PageActivationAuditTests_TheNavigationService_BuildsThePageInTheContainerRatherThanNavigatingTheFrame()
    {
        var navigationService = File.ReadAllText(Path.Combine(
            RepositoryPatternScan.FindRepositoryRoot(),
            "MTM_Waitlist.Core",
            "Services",
            "NavigationService.cs"));

        StringAssert.Contains(
            navigationService,
            "GetRequiredService(pageType)",
            "the navigation service must build the page in the container, because a page built by the frame cannot "
                + "be handed its view model by constructor");

        Assert.IsFalse(
            navigationService.Contains("_frame.Navigate(", StringComparison.Ordinal),
            "the navigation service activates a page through the frame's own Navigate, which builds the page with "
                + "the framework and cannot pass a constructor argument: that is the path this change removed");
    }

    [TestMethod]
    public void Audit_PageActivationAuditTests_NoLibraryHoldsAStaticServiceProvider()
    {
        var repositoryRoot = RepositoryPatternScan.FindRepositoryRoot();

        Assert.IsFalse(
            File.Exists(Path.Combine(repositoryRoot, "MTM_Waitlist.GenericRequest", "Services", "GenericRequestPageServices.cs")),
            "the static page locator is back, so a library-hosted screen can obtain a view model without the "
                + "container building it");

        var offenders = new List<string>();
        foreach (var project in Directory.EnumerateDirectories(repositoryRoot, "MTM_Waitlist.*"))
        {
            // The application root is the one place allowed to hold a provider: it owns the container. This test
            // project and the service host build throwaway ones of their own.
            if (project.EndsWith("MTM_Waitlist.Tests", StringComparison.Ordinal)
                || project.EndsWith("MTM_Waitlist.Mock.Service", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories))
            {
                if (IsBuildOutput(file))
                {
                    continue;
                }

                if (Regex.IsMatch(File.ReadAllText(file), @"static\s+IServiceProvider", RegexOptions.CultureInvariant))
                {
                    offenders.Add(Path.GetRelativePath(repositoryRoot, file));
                }
            }
        }

        Assert.AreEqual(
            0,
            offenders.Count,
            "these library files hold a static service provider, which is the second path to the same object that "
                + "MOD-002 removed: " + string.Join(", ", offenders));
    }

    [TestMethod]
    public void Audit_PageActivationAuditTests_NewRequestWizardPages_AreAllCoveredByTheActivationAudit()
    {
        var repositoryRoot = RepositoryPatternScan.FindRepositoryRoot();
        var discovered = EnumeratePageClasses(repositoryRoot)
            .Select(page => page.ClassName)
            .ToHashSet(StringComparer.Ordinal);
        var missing = s_newRequestWizardPages.Where(page => !discovered.Contains(page)).ToList();

        Assert.AreEqual(
            0,
            missing.Count,
            "The activation audit no longer sees every step of the New Request wizard, so it can no longer "
                + "prove that the wizard can be driven end to end. Missing: "
                + string.Join(", ", missing)
                + ". A renamed or relocated page must be re-listed here, not dropped.");
    }

    [TestMethod]
    public void Audit_PageActivationAuditTests_ThePagesThatAreNotRoutes_AreStillTheOnesPinnedHere()
    {
        var repositoryRoot = RepositoryPatternScan.FindRepositoryRoot();
        var exempted = new List<string>();
        var launchSurfaces = new List<string>();

        foreach (var (_, className, isLaunchStage) in EnumeratePageClasses(repositoryRoot))
        {
            if (s_pagesConstructedWithDependencies.Contains(className, StringComparer.Ordinal))
            {
                exempted.Add(className);
            }

            if (isLaunchStage)
            {
                launchSurfaces.Add(className);
            }
        }

        CollectionAssert.AreEquivalent(
            s_pagesConstructedWithDependencies,
            exempted,
            "The exemption list is pinned to the pages that are genuinely constructed with dependencies. If a "
                + "page was deleted the list is stale; if a page was added it must justify itself here rather "
                + "than escape the audit.");

        CollectionAssert.AreEquivalent(
            s_launchStagePages,
            launchSurfaces,
            "The launch surfaces are pinned to the pages the host builds and sets as the one window's content. If "
                + "a surface was deleted or stopped implementing ILaunchStageSurface the list is stale; a fifth "
                + "one must be reviewed here rather than escape the audit.");

        var routed = RoutePageTypes(repositoryRoot);

        foreach (var exempt in s_pagesConstructedWithDependencies.Concat(s_launchStagePages))
        {
            Assert.IsFalse(
                routed.Contains(exempt),
                $"'{exempt}' is exempt from being built by the container but a route now names it, so the "
                    + "exemption is wrong: either it is a route and must be registered, or the route is stale.");
        }
    }

    /// <summary>Every page type a route names, by simple name.</summary>
    /// <param name="repositoryRoot">The repository root.</param>
    /// <returns>The page type names, without duplicates.</returns>
    private static HashSet<string> RoutePageTypes(string repositoryRoot)
    {
        var routed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in Directory.EnumerateFiles(
            Path.Combine(repositoryRoot, RegistrationsFolder),
            "*.cs",
            SearchOption.TopDirectoryOnly))
        {
            foreach (Match match in s_routeRegistration.Matches(File.ReadAllText(file)))
            {
                routed.Add(SimpleName(match.Groups["page"].Value));
            }
        }

        return routed;
    }

    /// <summary>Every page type the composition root registers with the container, by simple name.</summary>
    /// <param name="repositoryRoot">The repository root.</param>
    /// <returns>The page type names, without duplicates.</returns>
    private static HashSet<string> RegisteredPageTypes(string repositoryRoot)
    {
        var registered = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in Directory.EnumerateFiles(
            Path.Combine(repositoryRoot, RegistrationsFolder),
            "*.cs",
            SearchOption.TopDirectoryOnly))
        {
            foreach (Match match in s_pageRegistration.Matches(File.ReadAllText(file)))
            {
                registered.Add(SimpleName(match.Groups["page"].Value));
            }
        }

        return registered;
    }

    /// <summary>The last segment of a possibly fully qualified type name.</summary>
    /// <param name="typeName">The type name as the registration writes it.</param>
    /// <returns>The simple type name.</returns>
    private static string SimpleName(string typeName) => typeName.Split('.')[^1];

    /// <summary>
    /// Finds every <c>Page</c>-derived class declared in a view code-behind file.
    /// </summary>
    /// <param name="repositoryRoot">The repository root.</param>
    /// <returns>Each page's path relative to the root, its class name, and whether it is a launch surface.</returns>
    private static IEnumerable<(string RelativePath, string ClassName, bool IsLaunchStage)> EnumeratePageClasses(string repositoryRoot)
    {
        foreach (var file in Directory.EnumerateFiles(repositoryRoot, "*.xaml.cs", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(repositoryRoot, file);
            if (IsBuildOutput(relativePath) || !relativePath.Contains($"{Path.DirectorySeparatorChar}Views{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var match = s_classDeclaration.Match(File.ReadAllText(file));
            if (!match.Success)
            {
                continue;
            }

            // `Page`, `Page, IServiceSearchHost` and `Microsoft.UI.Xaml.Controls.Page` all count; a
            // Window, ContentDialog or UserControl does not, because none of those is a route target.
            var bases = match.Groups["bases"].Value.Split(',', StringSplitOptions.TrimEntries);
            if (!bases.Any(baseType => string.Equals(
                baseType.Split('.')[^1],
                "Page",
                StringComparison.Ordinal)))
            {
                continue;
            }

            // A launch surface is content of the one window, built by the host rather than resolved for a route.
            var isLaunchStage = bases.Any(baseType => string.Equals(
                baseType.Split('.')[^1],
                "ILaunchStageSurface",
                StringComparison.Ordinal));

            yield return (relativePath, match.Groups["name"].Value, isLaunchStage);
        }
    }

    /// <summary>Reports whether the path is generated build output rather than source.</summary>
    /// <param name="relativePath">The path relative to the repository root.</param>
    /// <returns>True for <c>bin</c>, <c>obj</c> and test-results paths.</returns>
    private static bool IsBuildOutput(string relativePath)
    {
        var segments = relativePath.Split(Path.DirectorySeparatorChar);
        return segments.Any(segment => segment is "bin" or "obj" or "TestResults");
    }
}
