using System.Diagnostics;
using System.Globalization;
using Microsoft.Recognizers.Text;
using Microsoft.Recognizers.Text.Sequence;
using RecursiveAI.OneContact;
using RecursiveAI.OneContact.Bench;
using RecursiveAI.OneContact.Extraction;
using RecursiveAI.OneContact.Models;
using RecursiveAI.OneContact.Models.Accurate;
using RecursiveAI.OneContact.Models.Superset;
using RecursiveAI.OneContact.Models.Tier1;

// usage: eval-speed-extraction rules|tier1|models|accurate <weights directory>
// Registers the named tier (accurate: the fast tier and the accurate tier, as a project referencing both packages has them), then times, at steady state
// (3 s of warm-up, then the median of seven loops over eight pages of 24 staff blocks), HTML in, text in, and Microsoft.Recognizers.Text.Sequence on the text.
// Prints milliseconds per page and allocated bytes per page. Information only.
string tier = args[0];
string weights = args.Length > 1 ? args[1] : string.Empty;
var load = Stopwatch.StartNew();
switch (tier)
{
    case "tier1":
    {
        using FileStream s = File.OpenRead(Path.Combine(weights, "tier1", "tier1.onenlp"));
        Tier1Model m = Tier1Model.Load(s);
        ContactModels.Register(Tier1Model.PackageId, 1, m, m, m);
        break;
    }
    case "models":
    case "accurate":
    {
        using FileStream s = File.OpenRead(Path.Combine(weights, "models", "models.onenlp"));
        SupersetModel m = SupersetModel.Load(s);
        ContactModels.Register(SupersetModel.PackageId, 2, m, m, m);
        if (tier == "accurate")
        {
            using FileStream a = File.OpenRead(Path.Combine(weights, "accurate", "accurate.onenlp"));
            AccurateModel am = AccurateModel.Load(a);
            ContactModels.Register(AccurateModel.PackageId, 3, am, am, am, normalizationRank: 0);
        }

        break;
    }
}

var pages = Enumerable.Range(1, 8).Select(i => Inputs.MakePage(i, 24)).ToArray();
var extractor = new ContactExtractor { Sources = ExtractionSources.Markup | ExtractionSources.Text, DefaultRegion = Region.US };
int sink = 0;
foreach (var p in pages)
{
    sink += extractor.ExtractHtml(p.Html).Fields.Count + extractor.ExtractText(p.Text).Fields.Count;
}

load.Stop();
Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"tier {tier}: load and first pages {load.Elapsed.TotalMilliseconds:F0} ms"));
Time("HTML in", () => pages.Sum(p => extractor.ExtractHtml(p.Html).Fields.Count));
Time("text in", () => pages.Sum(p => extractor.ExtractText(p.Text).Fields.Count));
if (tier == "rules")
{
    Time("Recognizers.Text.Sequence on the text", () => pages.Sum(p => Recognizers(p.Text)));
}

Console.WriteLine("checksum " + sink);
Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"peak working set {Process.GetCurrentProcess().PeakWorkingSet64 / 1048576.0:F0} MB"));
return 0;

static int Recognizers(string text)
{
    int n = SequenceRecognizer.RecognizeEmail(text, Culture.English).Count;
    n += SequenceRecognizer.RecognizePhoneNumber(text, Culture.English).Count;
    return n + SequenceRecognizer.RecognizeURL(text, Culture.English).Count;
}

static void Time(string label, Func<int> work)
{
    var warm = Stopwatch.StartNew();
    while (warm.Elapsed.TotalSeconds < 3)
    {
        work();
    }

    var times = new List<double>();
    long bytes = 0;
    for (int i = 0; i < 7; i++)
    {
        long b0 = GC.GetAllocatedBytesForCurrentThread();
        var sw = Stopwatch.StartNew();
        for (int k = 0; k < 20; k++)
        {
            work();
        }

        sw.Stop();
        bytes = GC.GetAllocatedBytesForCurrentThread() - b0;
        times.Add(sw.Elapsed.TotalMilliseconds / (20 * 8));
    }

    times.Sort();
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{label,-40} {times[3]:F3} ms/page (min {times[0]:F3}, max {times[6]:F3})  {bytes / (20 * 8)} B/page"));
}
