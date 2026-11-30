using System.Text.RegularExpressions;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.Services;
using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_Settings;

/// <summary>
/// The plant's part-classification conversion: the codes, the words a person reads for them, and the kind each one
/// names.
/// </summary>
/// <remarks>
/// <para>
/// The mapping is the store's (<c>waitlist_part_classifications</c>), and the application ships the same rows so a
/// store that cannot be asked still answers identically. The first test is what keeps those two from drifting: it
/// reads the seed and fails if a row, a word or a kind differs from the rows in
/// <see cref="PartClassificationMap.BuiltIn"/>.
/// </para>
/// <para>
/// The rest lock the precedence the table cannot express on its own, which is the one rule this type owns: an
/// <c>EXP_*</c> product code outranks the commodity, the commodity decides whenever it names a kind, and the product
/// code only answers when the commodity named nothing.
/// </para>
/// </remarks>
[TestClass]
public sealed class PartClassificationMapTests
{
    /// <summary>One seeded row: <c>(UUID(), 'source', 'kind', 'code', 'name', 'type', rank, …)</c>.</summary>
    private static readonly Regex s_seedRow = new(
        @"\(UUID\(\),\s*'(?<source>[^']*)',\s*'(?<kind>[^']*)',\s*'(?<code>[^']*)',\s*'(?<name>[^']*)',\s*'(?<type>[^']*)'",
        RegexOptions.Compiled);

    [TestMethod]
    public void Audit_PartClassificationMapTests_TheShippedRowsAreExactlyTheSeededRows()
    {
        var seedPath = Path.Combine(
            RepositoryPatternScan.FindRepositoryRoot(),
            "Database",
            "Seeds",
            "Migrate",
            "seed_waitlist_part_classifications",
            "create.sql");

        Assert.IsTrue(File.Exists(seedPath), $"the seed that owns the mapping must exist: {seedPath}");

        var seeded = s_seedRow
            .Matches(File.ReadAllText(seedPath))
            .Select(match => $"{match.Groups["kind"].Value}|{match.Groups["code"].Value}|{match.Groups["name"].Value}|{match.Groups["type"].Value}")
            .OrderBy(row => row, StringComparer.Ordinal)
            .ToArray();

        var shipped = PartClassificationMap.BuiltIn.Rows
            .Select(row => $"{row.Kind}|{row.Code}|{row.DisplayName}|{row.PartType}")
            .OrderBy(row => row, StringComparer.Ordinal)
            .ToArray();

        Assert.AreEqual(seeded.Length, shipped.Length, "the seed and the shipped rows must carry the same number of codes");
        CollectionAssert.AreEquivalent(
            seeded,
            shipped,
            "a code, its words or its kind changed in one place and not the other, so the fallback would answer differently from the store");
    }

    [TestMethod]
    public void Audit_PartClassificationMapTests_AnExpenseProductCodeOutranksTheCommodity()
    {
        Assert.AreEqual(
            RequestPartType.Expense,
            PartClassificationMap.BuiltIn.Classify("EXP_PKG", "M Matl Flat"),
            "a packaging expense is an expense whatever material it is made of");
    }

    [TestMethod]
    public void Audit_PartClassificationMapTests_TheCommodityDecidesWheneverItNamesAKind()
    {
        Assert.AreEqual(
            RequestPartType.Coil,
            PartClassificationMap.BuiltIn.Classify("FG_PRESS", "M Matl Coil"),
            "a press-room finished good made from coil stock is named by its commodity");

        Assert.AreEqual(
            RequestPartType.Tooling,
            PartClassificationMap.BuiltIn.Classify("MFG_TOOLING", "T MFG Use Tools"),
            "the commodity names the kind and the product code agrees with it");
    }

    [TestMethod]
    public void Audit_PartClassificationMapTests_TheProductCodeAnswersOnlyWhenTheCommodityNamesNothing()
    {
        Assert.AreEqual(
            RequestPartType.Tooling,
            PartClassificationMap.BuiltIn.Classify("MFG_TOOLING", string.Empty),
            "a tooling product code with no commodity kind still names tooling");

        Assert.AreEqual(
            RequestPartType.Unknown,
            PartClassificationMap.BuiltIn.Classify("FG_PRESS", string.Empty),
            "a finished-good product code names no kind of its own, so nothing is claimed rather than guessed");
    }

    [TestMethod]
    public void Audit_PartClassificationMapTests_CustomerSuppliedMaterialIsSeparatedByItsOwnNumberAndWords()
    {
        Assert.AreEqual(
            RequestPartType.Coil,
            PartClassificationMap.BuiltIn.Classify("RM_PRESS", "M Matl Cust Sup", "MMCCS0001", ""),
            "the plant's own MMCCS suffix says the customer supplied coil");

        Assert.AreEqual(
            RequestPartType.Flatstock,
            PartClassificationMap.BuiltIn.Classify("RM_PRESS", "M Matl Cust Sup", "MMFCS0001", ""),
            "MMFCS is customer-supplied flatstock");

        Assert.AreEqual(
            RequestPartType.Flatstock,
            PartClassificationMap.BuiltIn.Classify("RM_PRESS", "M Matl Cust Sup", "CS-0001", "Sheet, .048"),
            "with no prefix to read, the description's material word decides");

        Assert.AreEqual(
            RequestPartType.CustomerSupplied,
            PartClassificationMap.BuiltIn.Classify("RM_PRESS", "M Matl Cust Sup", "CS-0001", "Customer material"),
            "a code that says only that the customer supplied it answers exactly that");
    }

    [TestMethod]
    public void Audit_PartClassificationMapTests_OnlyCoilAndFlatstockAreStockedAsWholePieces()
    {
        Assert.IsTrue(PartClassificationMap.BuiltIn.IsCoilOrFlatstock("RM_PRESS", "M Matl Coil"));
        Assert.IsTrue(PartClassificationMap.BuiltIn.IsCoilOrFlatstock("RM_PRESS", "M Matl Flat"));
        Assert.IsFalse(PartClassificationMap.BuiltIn.IsCoilOrFlatstock("RM_PRESS", "E Stamped Item"));
        Assert.IsFalse(
            PartClassificationMap.BuiltIn.IsCoilOrFlatstock("RM_PRESS", "M Matl Cust Sup", "CS-0001", "Customer material"),
            "customer-supplied material that names no form is not a coil either");
    }

    [TestMethod]
    public void Audit_PartClassificationMapTests_APartNumberPrefixIsNotAClassification()
    {
        // The plant's own master contradicts the prefixes: MMC also holds flatstock parts and MMF holds coils. A
        // number starting MMC with no code behind it must not be read as a coil.
        Assert.AreEqual(
            RequestPartType.Unknown,
            PartClassificationMap.BuiltIn.Classify(string.Empty, string.Empty, "MMC0000658", "Bracket"),
            "nothing classified the part, so nothing is claimed");
    }

    [TestMethod]
    public void Audit_PartClassificationMapTests_TheWordsAPersonReadsComeFromTheRows()
    {
        Assert.AreEqual(
            "Coil stock",
            PartClassificationMap.BuiltIn.DisplayNameFor(PartCodeKind.Commodity, "M Matl Coil"));
        Assert.AreEqual(
            "Press-room finished goods",
            PartClassificationMap.BuiltIn.DisplayNameFor(PartCodeKind.Product, "FG_PRESS"),
            "the plant's accounting heading is described in words a person reads");
        Assert.AreEqual(
            "No commodity code",
            PartClassificationMap.BuiltIn.DisplayNameFor(PartCodeKind.Commodity, string.Empty),
            "the parts that carry no code are named rather than left as a hole");
        Assert.AreEqual(string.Empty, PartClassificationMap.BuiltIn.DisplayNameFor(PartCodeKind.Commodity, "NOT A CODE"));
    }

    [TestMethod]
    public async Task Audit_PartClassificationMapTests_TheProviderReadsTheStoresRowsAndKeepsThemForTheSession()
    {
        var rows = new[]
        {
            StubRow("Commodity", "M Matl Coil", "Coil stock", "Coil"),
            StubRow("Product", "FG_PRESS", "Press-room finished goods", "Unknown"),
        };
        var helper = new StubMySqlHelperServer(rows);
        var provider = new PartClassificationProvider(helper);

        Assert.AreSame(PartClassificationMap.BuiltIn, provider.Current, "the shipped rows answer before the read");

        var map = await provider.RefreshAsync();

        Assert.AreEqual(RequestPartType.Coil, map.TypeOf(PartCodeKind.Commodity, "M Matl Coil"));
        Assert.AreSame(map, provider.Current);
        CollectionAssert.AreEqual(new[] { "sp_waitlist_part_classifications_get" }, helper.ProceduresAsked);
    }

    [TestMethod]
    public async Task Audit_PartClassificationMapTests_AReadThatAnswersNothingLeavesTheShippedRowsInForce()
    {
        var helper = new StubMySqlHelperServer([]);
        var provider = new PartClassificationProvider(helper);

        var map = await provider.RefreshAsync();

        Assert.AreSame(
            PartClassificationMap.BuiltIn,
            map,
            "an empty answer is not a mapping, so the shipped rows stay rather than the app classifying nothing");
    }

    private static Dictionary<string, object?> StubRow(string kind, string code, string name, string partType) =>
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["code_kind"] = kind,
            ["code"] = code,
            ["display_name"] = name,
            ["part_type"] = partType,
            ["sort_rank"] = 0,
            ["source"] = "InforVisual",
        };

    /// <summary>
    /// The store's read, answered from memory, recording which procedure was asked so a test can prove the provider
    /// reads the conversion rather than inventing it.
    /// </summary>
    private sealed class StubMySqlHelperServer(IReadOnlyList<Dictionary<string, object?>> rows) : IMySqlHelperServer
    {
        /// <summary>The procedures this stub was asked to run, in order.</summary>
        public List<string> ProceduresAsked { get; } = new();

        public Task<IReadOnlyList<Dictionary<string, object?>>> ExecuteStoredProcedureQueryAsync(
            string storedProcedureName,
            IReadOnlyDictionary<string, object?> parameters,
            MySqlDatabaseTarget databaseTarget,
            CancellationToken cancellationToken = default)
        {
            ProceduresAsked.Add(storedProcedureName);
            return Task.FromResult(rows);
        }

        public Task<int> ExecuteStoredProcedureNonQueryAsync(
            string storedProcedureName,
            IReadOnlyDictionary<string, object?> parameters,
            MySqlDatabaseTarget databaseTarget,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("The classification read never writes.");
    }
}
