using System.Buffers;
using System.Diagnostics;
using System.Globalization;
using RecursiveAI.OneContact.Addresses.Parsing;

namespace RecursiveAI.OneContact.Bench;

/// <summary>
/// Which path each US gold address takes: <c>address-paths &lt;tier&gt;</c>. Each address is read with the country given, first rules only
/// (no model registered), then with the model package registered; an address whose time rises more than threefold with the model registered
/// is one the rules left to the model. Prints counts and mean times per path, with the country given and with none.
/// </summary>
internal static class AddressPaths
{
    private const int Reps = 200;

    public static int Run(string tier)
    {
        string path = Environment.GetEnvironmentVariable("ONECONTACT_ADDRESS_GOLD") ?? "testdata/addresses/parse-gold.tsv";
        string[] texts = File.ReadLines(path).Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('\t')).Where(c => c[1] == "US")
            .Select(c => c[2].Replace("\\n", "\n", StringComparison.Ordinal)).ToArray();
        foreach (Region region in new[] { Region.US, Region.Unknown })
        {
            double[] rules = Time(texts, region, out int refused);
            double[] withModel;
            using (ModelTiers.Register(tier))
            {
                withModel = Time(texts, region, out _);
            }

            double[] rulesAgain = Time(texts, region, out _);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  rules-only again after the model was removed: mean {rulesAgain.Average():F2} us, median {rulesAgain.OrderBy(x => x).ElementAt(texts.Length / 2):F2} us"));
            int viaModel = 0;
            double ruleSum = 0, modelPathSum = 0, modelPathRules = 0, allSum = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                allSum += withModel[i];
                ruleSum += rules[i];
                if (withModel[i] > 3 * rules[i])
                {
                    viaModel++;
                    modelPathSum += withModel[i];
                    modelPathRules += rules[i];
                }
            }

            double n = texts.Length;
            string line = string.Create(CultureInfo.InvariantCulture,
                $"{tier} country={(region == Region.US ? "US" : "none")}: {texts.Length} addresses; rules-only status not Done {refused}; rules-only mean {ruleSum / n:F2} us; with model mean {allSum / n:F2} us; " +
                $"asked the model {viaModel}; those cost {(viaModel == 0 ? 0 : modelPathSum / viaModel):F2} us with the model ({(viaModel == 0 ? 0 : modelPathRules / viaModel):F2} us rules only); " +
                $"the other {texts.Length - viaModel} cost {(allSum - modelPathSum) / Math.Max(1, texts.Length - viaModel):F2} us");
            Console.WriteLine(line);
            double[] sortedRules = (double[])rules.Clone();
            Array.Sort(sortedRules);
            double[] sortedWith = (double[])withModel.Clone();
            Array.Sort(sortedWith);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  median rules-only {sortedRules[texts.Length / 2]:F2} us, with model {sortedWith[texts.Length / 2]:F2} us; 90th percentile {sortedRules[texts.Length * 9 / 10]:F2} / {sortedWith[texts.Length * 9 / 10]:F2}; slowest rules-only {sortedRules[^1]:F1} / {sortedRules[^2]:F1} / {sortedRules[^3]:F1}; texts slower rules-only than with model {Enumerable.Range(0, texts.Length).Count(i => rules[i] > 1.5 * withModel[i])}"));
        }

        return 0;
    }

    private static double[] Time(string[] texts, Region region, out int refused)
    {
        refused = 0;
        var us = new double[texts.Length];
        // Let tiered compilation settle on the whole mix before anything is timed, so the first pass is not charged for the compiler.
        for (int w = 0; w < 30; w++)
        {
            foreach (string t in texts)
            {
                _ = RuleAddressParser.TryParse(t, region, out _, out _);
            }
        }

        for (int i = 0; i < texts.Length; i++)
        {
            for (int w = 0; w < 5; w++)
            {
                _ = RuleAddressParser.TryParse(texts[i], region, out _, out _);
            }

            long start = Stopwatch.GetTimestamp();
            OperationStatus status = default;
            for (int r = 0; r < Reps; r++)
            {
                status = RuleAddressParser.TryParse(texts[i], region, out _, out _);
            }

            us[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds / Reps;
            refused += status == OperationStatus.Done ? 0 : 1;
        }

        return us;
    }
}
