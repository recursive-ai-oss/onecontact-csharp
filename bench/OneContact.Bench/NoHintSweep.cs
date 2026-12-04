using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using RecursiveAI.OneContact.Addresses.Parsing;

namespace RecursiveAI.OneContact.Bench;

/// <summary>
/// Reads addresses with no country hint and counts, per country of the text, how many come back as the United States or Canada when the text is from
/// another country. Input is a synthetic file (<c>CC</c>, street, last line and country name, tab separated; each row is read in six forms: several
/// lines, comma separated or run on, with and without the country line) and the first lines of every <c>*.dev.jsonl</c> register render in the given folders. The model
/// package is chosen by the tier: <c>rules</c>, <c>tier1</c> or <c>models</c> (weights from <c>ONECONTACT_WEIGHTS</c>). Run as
/// <c>sweep-nohint &lt;tier&gt; &lt;output file&gt; &lt;synthetic file&gt; &lt;per-country count&gt; &lt;folder&gt;...</c>.
/// </summary>
internal static class NoHintSweep
{
    /// <summary>
    /// Reads each text (<c>\n</c> for a line break) under the tier with no hint, or with the country in the <c>HINT</c> environment variable, and prints the status, the
    /// country, the facts, the Postal and Display renderings (label and single line) and every field. Run as <c>read-nohint &lt;tier&gt; &lt;text&gt;...</c>.
    /// </summary>
    public static int Read(string[] args)
    {
        using IDisposable? scope = RegisterAsPackage(args[0]);
        string? hintText = Environment.GetEnvironmentVariable("HINT");
        Region hint = string.IsNullOrEmpty(hintText) ? Region.Unknown : Region.Parse(hintText);
        foreach (string raw in args.Skip(1))
        {
            string text = raw.Replace("\\n", "\n", StringComparison.Ordinal);
            OperationStatus s = RuleAddressParser.TryParse(text, hint, out ParsedAddress? a, out ParseDetail d);
            Console.WriteLine($"{raw} => {s} {d.PrimaryReason} {a?.Country.Code} {a?.Facts}");
            if (a is null)
            {
                continue;
            }

            Console.WriteLine($"    postal: {a.ToString(AddressStyle.Postal, AddressLayout.SingleLine).Replace("\n", "|", StringComparison.Ordinal)}  display: {a.ToString(AddressStyle.Display, AddressLayout.SingleLine).Replace("\n", "|", StringComparison.Ordinal)}");
            Console.WriteLine($"    postal label: {a.ToString(AddressStyle.Postal).Replace("\n", "|", StringComparison.Ordinal)}");
            foreach (ParsedAddressField f in a.Fields)
            {
                if (f.Name == "postal-code")
                {
                    Console.WriteLine($"    {f.Name}={f.Text} -> {f.Standard} [{f.Span.Start}+{f.Span.Length}] {f.Source}");
                }
            }
        }

        return 0;
    }

    // Registers the weights the way the package does (its id and rank), so that behaviour that depends on the package id, such as the Tier 1 package never reading a Tier 2
    // address, is the package's and not that of a scoped model. One tier per process.
    private static IDisposable? RegisterAsPackage(string tier)
    {
        string root = Environment.GetEnvironmentVariable("ONECONTACT_WEIGHTS") ?? throw new InvalidOperationException("set ONECONTACT_WEIGHTS");
        switch (tier)
        {
            case "rules":
                return null;
            case "tier1":
                using (FileStream s = File.OpenRead(Path.Combine(root, "tier1", "tier1.onenlp")))
                {
                    RecursiveAI.OneContact.Models.Tier1.Tier1Model m = RecursiveAI.OneContact.Models.Tier1.Tier1Model.Load(s);
                    RecursiveAI.OneContact.Models.ContactModels.Register(RecursiveAI.OneContact.Models.Tier1.Tier1Model.PackageId, 1, m, m, m);
                }

                return null;
            default:
                using (FileStream s = File.OpenRead(Path.Combine(root, "models", "models.onenlp")))
                {
                    RecursiveAI.OneContact.Models.Superset.SupersetModel m = RecursiveAI.OneContact.Models.Superset.SupersetModel.Load(s);
                    RecursiveAI.OneContact.Models.ContactModels.Register(RecursiveAI.OneContact.Models.Superset.SupersetModel.PackageId, 2, m, m, m);
                }

                return null;
        }
    }

    public static int Run(string[] args)
    {
        string tier = args[0];
        using var w = new StreamWriter(args[1], false, new UTF8Encoding(false)) { NewLine = "\n" };
        int per = int.Parse(args[3], CultureInfo.InvariantCulture);
        using IDisposable? scope = RegisterAsPackage(tier);
        var table = new SortedDictionary<string, int[]>(StringComparer.Ordinal);

        foreach (string line in File.ReadLines(args[2]))
        {
            string[] f = line.Split('\t');
            string[] forms =
            [
                f[1] + "\n" + f[2],
                f[1] + "\n" + f[2] + "\n" + f[3],
                f[1] + ", " + f[2],
                f[1] + ", " + f[2] + ", " + f[3],
                f[1] + " " + f[2],
                f[1] + " " + f[2] + " " + f[3],
            ];
            foreach (string text in forms)
            {
                Count(w, table, "syn:" + f[0], f[0], text);
            }
        }

        foreach (string dir in args.Skip(4))
        {
            foreach (string file in Directory.GetFiles(dir, "*.dev.jsonl").Order(StringComparer.Ordinal))
            {
                string cc = Path.GetFileName(file)[..2].ToUpperInvariant();
                foreach (string line in File.ReadLines(file).Take(per))
                {
                    using JsonDocument doc = JsonDocument.Parse(line);
                    Count(w, table, "dev:" + cc, cc, doc.RootElement.GetProperty("text").GetString()!);
                }
            }
        }

        w.WriteLine("set total usca-read own-country other-country undetermined refused");
        foreach ((string key, int[] c) in table)
        {
            w.WriteLine($"{key} {c[0]} {c[1]} {c[2]} {c[3]} {c[4]} {c[5]}");
            Console.WriteLine($"{tier} {key} n={c[0]} usca={c[1]} own={c[2]} other={c[3]} undet={c[4]} refused={c[5]}");
        }

        return 0;
    }

    private static void Count(StreamWriter w, SortedDictionary<string, int[]> table, string key, string cc, string text)
    {
        if (!table.TryGetValue(key, out int[]? c))
        {
            table[key] = c = new int[6];
        }

        c[0]++;
        WriteHinted(w, cc, text);
        OperationStatus s = RuleAddressParser.TryParse(text, Region.Unknown, out ParsedAddress? a, out _);
        string result;
        if (s != OperationStatus.Done || a is null)
        {
            c[5]++;
            result = "refused";
        }
        else if (a.Country.IsUnknown)
        {
            c[4]++;
            result = "undetermined";
        }
        else
        {
            result = a.Country.Code;
            if (a.Country.Code == cc)
            {
                c[2]++;
            }
            else
            {
                c[3]++;
            }

            bool usca = a.Country == Region.US || a.Country == Region.CA;
            if (usca && cc != "US" && cc != "CA")
            {
                c[1]++;
                w.WriteLine($"USCA {cc} {text.Replace("\n", "\\n", StringComparison.Ordinal)} => {result}");
            }
        }
    }

    // Every read is written in full (country, facts and the canonical form) so that two builds can be compared with diff; the hinted read is written for the
    // text's own country when the rules handle it, to show that a change leaves hinted reads as they were.
    private static void WriteHinted(StreamWriter w, string cc, string text)
    {
        string flat = text.Replace("\n", "\\n", StringComparison.Ordinal);
        Region hint = Region.TryParse(cc, out Region r) ? r : Region.Unknown;
        if (!hint.IsUnknown)
        {
            OperationStatus hs = RuleAddressParser.TryParse(text, hint, out ParsedAddress? ha, out ParseDetail hd);
            w.WriteLine($"H {cc} {flat} => {Describe(hs, ha, hd)}");
        }

        OperationStatus ns = RuleAddressParser.TryParse(text, Region.Unknown, out ParsedAddress? na, out ParseDetail nd);
        w.WriteLine($"N {cc} {flat} => {Describe(ns, na, nd)}");
    }

    private static string Describe(OperationStatus s, ParsedAddress? a, ParseDetail d) =>
        s != OperationStatus.Done || a is null ? $"{s} {d.PrimaryReason}" : $"{a.Country.Code} {a.Facts} {a.ToString().Replace("\n", "\\n", StringComparison.Ordinal)}";
}
