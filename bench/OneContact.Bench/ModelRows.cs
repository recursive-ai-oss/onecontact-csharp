using System.Diagnostics;
using System.Globalization;
using BenchmarkDotNet.Attributes;
using RecursiveAI.OneContact.Addresses.Parsing;
using RecursiveAI.OneContact.Extraction;
using RecursiveAI.OneContact.Models;
using RecursiveAI.OneContact.Models.Accurate;
using RecursiveAI.OneContact.Models.Superset;
using RecursiveAI.OneContact.Models.Tier1;

namespace RecursiveAI.OneContact.Bench;

/// <summary>
/// Loads the model package named by a tier and registers it for the current scope, as a project referencing that package would have it:
/// <c>tier1</c> (<c>.Models.Tier1</c>), <c>models</c> (<c>.Models</c>), <c>accurate</c> (<c>.Models</c> with <c>.Models.Accurate</c>: the fast tier reads
/// addresses and names and the accurate tier reads running text). <c>ONECONTACT_WEIGHTS</c> names a folder holding <c>tier1/tier1.onenlp</c>,
/// <c>models/models.onenlp</c> and <c>accurate/accurate.onenlp</c>.
/// </summary>
internal static class ModelTiers
{
    internal static IDisposable Register(string tier)
    {
        string root = Environment.GetEnvironmentVariable("ONECONTACT_WEIGHTS") ?? throw new InvalidOperationException("set ONECONTACT_WEIGHTS");
        string Path(string folder, string file) => System.IO.Path.Combine(root, folder, file);
        if (tier == "tier1")
        {
            using FileStream s = File.OpenRead(Path("tier1", "tier1.onenlp"));
            Tier1Model m = Tier1Model.Load(s);
            return ContactModels.Use(m, m, m);
        }

        using FileStream f = File.OpenRead(Path("models", "models.onenlp"));
        SupersetModel fast = SupersetModel.Load(f);
        if (tier == "models")
        {
            return ContactModels.Use(fast, fast, fast);
        }

        using FileStream a = File.OpenRead(Path("accurate", "accurate.onenlp"));
        AccurateModel accurate = AccurateModel.Load(a);
        return ContactModels.Use(fast, fast, accurate);
    }
}

/// <summary>US addresses (the same inputs as <see cref="AddressCompareRow"/>) with a model package referenced, country given and not given.</summary>
[MemoryDiagnoser]
public class AddressModelRow
{
    private string[] _texts = [];
    private IDisposable? _scope;

    /// <summary>The model package: tier1 or models.</summary>
    [Params("tier1", "models")]
    public string Tier { get; set; } = "tier1";

    /// <summary>Reads the US rows of the gold set and registers the model.</summary>
    [GlobalSetup]
    public void Setup()
    {
        string path = Environment.GetEnvironmentVariable("ONECONTACT_ADDRESS_GOLD") ?? "testdata/addresses/parse-gold.tsv";
        _texts = File.ReadLines(path).Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('\t')).Where(c => c[1] == "US").Select(c => c[2].Replace("\\n", "\n", StringComparison.Ordinal)).ToArray();
        _scope = ModelTiers.Register(Tier);
    }

    /// <summary>Removes the registration.</summary>
    [GlobalCleanup]
    public void Cleanup() => _scope?.Dispose();

    /// <summary>Told the addresses are American.</summary>
    /// <returns>The number read.</returns>
    [Benchmark(OperationsPerInvoke = 100)]
    public int OursUs()
    {
        int n = 0;
        for (int i = 0; i < 100; i++)
        {
            n += RuleAddressParser.TryParse(_texts[i % _texts.Length], Region.US, out _, out _) == System.Buffers.OperationStatus.Done ? 1 : 0;
        }

        return n;
    }

    /// <summary>No country given.</summary>
    /// <returns>The number read.</returns>
    [Benchmark(OperationsPerInvoke = 100)]
    public int OursNoCountry()
    {
        int n = 0;
        for (int i = 0; i < 100; i++)
        {
            n += RuleAddressParser.TryParse(_texts[i % _texts.Length], Region.Unknown, out _, out _) == System.Buffers.OperationStatus.Done ? 1 : 0;
        }

        return n;
    }
}

/// <summary>The names of <see cref="NameCompareRow"/> with a model package referenced.</summary>
[MemoryDiagnoser]
public class NameTierRow
{
    private IDisposable? _scope;

    /// <summary>The model package: tier1 or models.</summary>
    [Params("tier1", "models")]
    public string Tier { get; set; } = "tier1";

    /// <summary>Registers the model.</summary>
    [GlobalSetup]
    public void Setup() => _scope = ModelTiers.Register(Tier);

    /// <summary>Removes the registration.</summary>
    [GlobalCleanup]
    public void Cleanup() => _scope?.Dispose();

    /// <summary>This library, <c>PersonName.TryParse</c> with the model.</summary>
    /// <returns>The number parsed.</returns>
    [Benchmark(OperationsPerInvoke = 38)]
    public int OursPersonName()
    {
        int n = 0;
        foreach (string text in Inputs.Names)
        {
            n += PersonName.TryParse(text, out _) ? 1 : 0;
        }

        return n;
    }
}

/// <summary>The pages of <see cref="ExtractionCompareRow"/> with a model package referenced (accurate: with the accurate tier reading running text).</summary>
[MemoryDiagnoser]
public class ExtractionTierRow
{
    private Inputs.Page[] _pages = [];
    private ContactExtractor _both = new();
    private IDisposable? _scope;

    /// <summary>The model packages: tier1, models, or accurate (with models).</summary>
    [Params("tier1", "models", "accurate")]
    public string Tier { get; set; } = "tier1";

    /// <summary>Builds the pages and registers the model.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _pages = Enumerable.Range(1, 8).Select(i => Inputs.MakePage(i, 24)).ToArray();
        _both = new ContactExtractor { Sources = ExtractionSources.Markup | ExtractionSources.Text, DefaultRegion = Region.US };
        _scope = ModelTiers.Register(Tier);
    }

    /// <summary>Removes the registration.</summary>
    [GlobalCleanup]
    public void Cleanup() => _scope?.Dispose();

    /// <summary>HTML in, records out.</summary>
    /// <returns>The number of fields.</returns>
    [Benchmark(OperationsPerInvoke = 8)]
    public int OursHtml()
    {
        int n = 0;
        foreach (Inputs.Page page in _pages)
        {
            n += _both.ExtractHtml(page.Html).Fields.Count;
        }

        return n;
    }

    /// <summary>Plain text in.</summary>
    /// <returns>The number of fields.</returns>
    [Benchmark(OperationsPerInvoke = 8)]
    public int OursText()
    {
        int n = 0;
        foreach (Inputs.Page page in _pages)
        {
            n += _both.ExtractText(page.Text).Fields.Count;
        }

        return n;
    }
}

/// <summary>Load time and first calls with a model package, in a fresh process: <c>model-first-use &lt;tier&gt;</c>.</summary>
internal static class ModelFirstUse
{
    /// <summary>Loads the tier, makes one address, name and text-extraction call, then a short loop of each, and prints the times and the process's peak working set.</summary>
    /// <param name="tier">tier1, models or accurate.</param>
    /// <returns>Zero.</returns>
    public static int Run(string tier)
    {
        long start = Stopwatch.GetTimestamp();
        using IDisposable scope = ModelTiers.Register(tier);
        double load = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long t1 = Stopwatch.GetTimestamp();
        _ = PostalAddress.TryParse("1600 Pennsylvania Ave NW, Washington, DC 20500", out _, out _);
        _ = PersonName.TryParse("DR. MARIA JOSE GARCIA LOPEZ", out _, out _);
        new ContactExtractor { DefaultRegion = Region.US }.ExtractText("Jane Smith, Acme Inc, 1600 Pennsylvania Ave NW, Washington, DC 20500, jane@acme.com, (202) 456-1111");
        double first = Stopwatch.GetElapsedTime(t1).TotalMilliseconds;
        var page = Inputs.MakePage(1, 24);
        var extractor = new ContactExtractor { Sources = ExtractionSources.Markup | ExtractionSources.Text, DefaultRegion = Region.US };
        for (int i = 0; i < 20; i++)
        {
            extractor.ExtractText(page.Text);
            extractor.ExtractHtml(page.Html);
            foreach (string n in Inputs.Names)
            {
                _ = PersonName.TryParse(n, out _);
            }
        }

        Process p = Process.GetCurrentProcess();
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"| {tier} | {load:F0} | {first:F0} | {p.PeakWorkingSet64 / 1048576.0:F0} |"));
        return 0;
    }
}
