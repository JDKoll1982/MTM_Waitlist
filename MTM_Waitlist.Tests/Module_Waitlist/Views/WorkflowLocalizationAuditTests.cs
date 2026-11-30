using System.Text.RegularExpressions;
using System.Xml.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_Waitlist.Views;

/// <summary>
/// The two-workflow localization guardrail: no text-bearing element in the New Request wizard or the generic
/// request flow carries inline English, and every resource identifier either workflow names resolves in a
/// shipped resource file (UX-001, DEV-001; FR-037, FR-038, FR-040).
/// </summary>
/// <remarks>
/// <para>
/// <b>What it reads.</b> The XAML of both workflows, as text that is also XML: an element counts as carrying
/// inline English when one of the visible-text properties holds a literal rather than a binding, and it is
/// satisfied only by an <c>x:Uid</c> on that same element. The properties are the six that put words on screen in
/// this repository, <c>Text</c>, <c>Content</c>, <c>Header</c>, <c>PlaceholderText</c>, <c>Title</c> and
/// <c>Message</c>; the last two are on the <c>InfoBar</c>s, which the register's count of 31 did not reach.
/// </para>
/// <para>
/// <b>Why a test and not a review.</b> Thirty-one literals accumulated across four screens while every other
/// screen in the same wizard was localized, which is what a rule held only by review produces. The failure
/// message names the file and the element so the fix is a one-line edit rather than an investigation.
/// </para>
/// </remarks>
[TestClass]
public sealed class WorkflowLocalizationAuditTests
{
    /// <summary>The XAML language namespace, where <c>x:Uid</c> lives.</summary>
    private static readonly XNamespace s_xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <summary>The properties that put words on screen.</summary>
    private static readonly string[] s_textProperties =
    [
        "Text",
        "Content",
        "Header",
        "PlaceholderText",
        "Title",
        "Message",
    ];

    /// <summary>Matches a resw key declaration.</summary>
    private static readonly Regex s_resourceKey = new(
        "<data\\s+name=\"(?<key>[^\"]+)\"",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    [TestMethod]
    public void Audit_WorkflowLocalizationAuditTests_EveryTextBearingElement_CarriesAResourceIdentifier()
    {
        var pages = WorkflowPages();

        Assert.IsTrue(pages.Count >= 20, $"Only {pages.Count} workflow pages were found, so a clean result would prove nothing.");

        var violations = new List<string>();

        foreach (var page in pages)
        {
            var document = Load(page);

            foreach (var element in document.Descendants())
            {
                var uid = element.Attribute(s_xaml + "Uid")?.Value;

                foreach (var property in s_textProperties)
                {
                    var value = element.Attribute(property)?.Value;

                    // A binding or a resource reference is not English in the markup, and an element that already
                    // names a resource group carries its text from the resource file.
                    if (string.IsNullOrWhiteSpace(value) || value.StartsWith('{') || !string.IsNullOrEmpty(uid))
                    {
                        continue;
                    }

                    violations.Add($"{page}: <{element.Name.LocalName}> {property}=\"{value}\"");
                }
            }
        }

        Assert.AreEqual(
            0,
            violations.Count,
            "These elements carry inline English instead of a resource identifier, so the two workflows show two "
                + "languages:"
                + Environment.NewLine
                + string.Join(Environment.NewLine, violations));
    }

    [TestMethod]
    public void Audit_WorkflowLocalizationAuditTests_EveryResourceIdentifierInEitherWorkflow_Resolves()
    {
        var keys = ResourceKeys();

        Assert.IsTrue(keys.Count > 900, $"Only {keys.Count} resource keys were found, so a clean result would prove nothing.");

        var unresolved = new List<string>();

        foreach (var page in WorkflowPages())
        {
            foreach (Match match in Regex.Matches(File.ReadAllText(page), "x:Uid=\"(?<uid>[^\"]+)\""))
            {
                var uid = match.Groups["uid"].Value;
                var resolves = keys.Contains(uid) || keys.Any(key => key.StartsWith(uid + ".", StringComparison.Ordinal));

                if (!resolves)
                {
                    unresolved.Add($"{page}: x:Uid=\"{uid}\"");
                }
            }
        }

        Assert.AreEqual(
            0,
            unresolved.Count,
            "These resource identifiers resolve to nothing in a shipped resource file, so their element draws no "
                + "localized text:"
                + Environment.NewLine
                + string.Join(Environment.NewLine, unresolved));
    }

    [TestMethod]
    public void Audit_WorkflowLocalizationAuditTests_NoWorkflowPageStillCarriesAnInlineSentenceInTheViewModels()
    {
        var root = RepositoryPatternScan.FindRepositoryRoot();
        var viewModels = Directory.EnumerateFiles(
            Path.Combine(root, "MTM_Waitlist.Waitlist.NewRequest", "ViewModels"),
            "*.cs",
            SearchOption.TopDirectoryOnly);

        var offenders = new List<string>();

        foreach (var file in viewModels)
        {
            foreach (var line in File.ReadLines(file))
            {
                // A sentence assigned to a property is text a person reads. A line that resolves it through the
                // resource mechanism is exactly what this asserts, so it is not an offender; a bare literal is.
                if (!Regex.IsMatch(line, @"(Heading|StatusMessage|RequestCountText|EmptyMessage)\s*=\s*""[A-Z][^""]{15,}""", RegexOptions.CultureInvariant))
                {
                    continue;
                }

                if (line.Contains("GetLocalized", StringComparison.Ordinal)
                    || line.Contains("FormatRequestCount", StringComparison.Ordinal))
                {
                    continue;
                }

                offenders.Add($"{Path.GetFileName(file)}: {line.Trim()}");
            }
        }

        Assert.AreEqual(
            0,
            offenders.Count,
            "These view models still build a sentence in code, so the step carries English the resource file never "
                + "sees (FR-039):" + Environment.NewLine + string.Join(Environment.NewLine, offenders));
    }

    /// <summary>Every XAML page of the two workflows, addressed from the repository root.</summary>
    /// <returns>The page paths.</returns>
    private static List<string> WorkflowPages()
    {
        var root = RepositoryPatternScan.FindRepositoryRoot();
        var pages = new List<string>();

        pages.AddRange(Directory.EnumerateFiles(Path.Combine(root, "Module_Waitlist", "Views"), "NewRequest*.xaml", SearchOption.TopDirectoryOnly));
        pages.AddRange(Directory.EnumerateFiles(Path.Combine(root, "MTM_Waitlist.GenericRequest", "Views"), "*.xaml", SearchOption.TopDirectoryOnly));
        pages.AddRange(Directory.EnumerateFiles(Path.Combine(root, "Module_GenericRequest", "Views"), "GenericRequestDunnagePage.xaml", SearchOption.TopDirectoryOnly));

        return pages;
    }

    /// <summary>Every resource key the two shipped resource files declare.</summary>
    /// <returns>The keys, without duplicates.</returns>
    private static HashSet<string> ResourceKeys()
    {
        var root = RepositoryPatternScan.FindRepositoryRoot();
        var keys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in new[]
        {
            Path.Combine(root, "Strings", "en-us", "Resources.resw"),
            Path.Combine(root, "MTM_Waitlist.GenericRequest", "Strings", "en-us", "Resources.resw"),
        })
        {
            if (!File.Exists(file))
            {
                continue;
            }

            foreach (Match match in s_resourceKey.Matches(File.ReadAllText(file)))
            {
                keys.Add(match.Groups["key"].Value);
            }
        }

        return keys;
    }

    /// <summary>Loads one page's markup as XML, so the check reads elements rather than lines.</summary>
    /// <param name="path">The page's path.</param>
    /// <returns>The parsed document.</returns>
    private static XDocument Load(string path)
    {
        try
        {
            return XDocument.Load(path);
        }
        catch (System.Xml.XmlException ex)
        {
            Assert.Fail($"{path} is not well-formed XAML, so the localization guardrail cannot read it: {ex.Message}");
            throw;
        }
    }
}
