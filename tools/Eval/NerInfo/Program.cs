using System.Text;
using System.Text.Json;
using RecursiveAI.OneContact;
using RecursiveAI.OneContact.Extraction;
using RecursiveAI.OneContact.Extraction.Markup;
using RecursiveAI.OneContact.Extraction.Text;
using RecursiveAI.OneNlp;
using RecursiveAI.OneNlp.Models.English;
using RecursiveAI.OneNlp.Models.Multilingual;
using RecursiveAI.OneHtml;
using static OneContact.Eval.Extract.Io;

// usage:
//   eval-ner ner <in.jsonl> <out.jsonl> english|multilingual   person and organization entities of OneNLP's English model, as {id, fields:[{type,start,end,text}]}
//                                                              with UTF-16 offsets into each item's text (the format of the other reference systems)
//   eval-ner map <set-dir> <chars.jsonl> <out.jsonl>           the same spans as bytes of the stored page (web sets)
// Input lines: {id, text}. Only entity counts are printed.
if (args.Length < 4)
{
    Console.Error.WriteLine("usage: eval-ner ner <in> <out> english|multilingual | map <set-dir> <chars> <out>");
    return 64;
}

return args[0] switch
{
    "ner" => Ner(args[1], args[2], args[3]),
    "map" => MapSpans(args[1], args[2], args[3]),
    _ => 64,
};

static int Ner(string input, string output, string which)
{
    using Pipeline pipeline = which == "english" ? EnglishModel.Load() : MultilingualModel.Load("en");
    int items = 0;
    int persons = 0;
    int orgs = 0;
    using StreamWriter o = new(output, false, new UTF8Encoding(false));
    foreach (JsonElement item in Lines(input))
    {
        string text = item.GetProperty("text").GetString()!;
        // The same cap as the spaCy run, so every system reads the same text.
        if (text.Length > 100000)
        {
            text = text[..100000];
        }

        Doc doc = pipeline.Process(text);
        var fields = new List<(string Type, int Start, int End, string Text)>();
        foreach (Span e in doc.Ents)
        {
            string? type = e.Label switch { "PER" or "PERSON" => "person", "ORG" => "org", _ => null };
            if (type is null)
            {
                continue;
            }

            fields.Add((type, e.StartChar, e.EndChar, e.Text));
            if (type == "person") { persons++; } else { orgs++; }
        }

        o.WriteLine(Json(w =>
        {
            w.WriteStartObject();
            w.WriteString("id", item.GetProperty("id").GetString());
            w.WriteStartArray("fields");
            foreach (var f in fields)
            {
                w.WriteStartObject();
                w.WriteString("type", f.Type);
                w.WriteNumber("start", f.Start);
                w.WriteNumber("end", f.End);
                w.WriteString("text", f.Text);
                w.WriteEndObject();
            }

            w.WriteEndArray();
            w.WriteEndObject();
        }));
        items++;
    }

    Console.WriteLine($"items {items} person {persons} org {orgs}");
    return 0;
}

static int MapSpans(string dir, string charsPath, string output)
{
    var pages = Pages(dir).ToDictionary(p => p.GetProperty("id").GetString()!);
    int n = 0;
    int unmapped = 0;
    using StreamWriter o = new(output, false, new UTF8Encoding(false));
    foreach (JsonElement pred in Lines(charsPath))
    {
        string id = pred.GetProperty("id").GetString()!;
        var (ctx, view) = ViewOf(dir, pages[id]);
        var fields = new List<(string Type, int Start, int End, string Text)>();
        foreach (JsonElement f in pred.GetProperty("fields").EnumerateArray())
        {
            TextRange range = view.RangeOf(f.GetProperty("start").GetInt32(), f.GetProperty("end").GetInt32(), out _, out _);
            if (!range.IsPresent)
            {
                unmapped++;
                continue;
            }

            SourceSpan span = ctx.ToSpan(range);
            fields.Add((f.GetProperty("type").GetString()!, span.Start, span.Start + span.Length, f.GetProperty("text").GetString()!));
        }

        o.WriteLine(Json(w =>
        {
            w.WriteStartObject();
            w.WriteString("id", id);
            w.WriteStartArray("fields");
            foreach (var f in fields)
            {
                w.WriteStartObject();
                w.WriteString("type", f.Type);
                w.WriteNumber("start", f.Start);
                w.WriteNumber("end", f.End);
                w.WriteString("text", f.Text);
                w.WriteEndObject();
            }

            w.WriteEndArray();
            w.WriteEndObject();
        }));
        n++;
    }

    Console.WriteLine($"pages {n} unmapped spans {unmapped}");
    return 0;
}
