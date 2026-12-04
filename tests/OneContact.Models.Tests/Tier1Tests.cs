using System.Buffers;
using RecursiveAI.OneContact.Addresses;
using RecursiveAI.OneContact.Addresses.Parsing;
using RecursiveAI.OneContact.Models;
using RecursiveAI.OneContact.Models.Tier1;
using RecursiveAI.OneContact.Names;

namespace RecursiveAI.OneContact.Models.Tests;

/// <summary>
/// The Tier 1 package. Tests that need trained weights read them from the file named by the environment variable ONECONTACT_TIER1_MODEL
/// (a pipeline file written by the Tier 1 recipe) and are skipped without it, so a development build still passes.
/// </summary>
public class Tier1Tests
{
    // One fictitious street per country and group on a real postcode form, read with no hint. Ambiguous: the postcode's shape is shared (four or five digits alone), so
    // without a country line the country may come back unknown (a word of the street can still tell it); with the country line it is told.
    private static readonly (string Street, string LastLine, string Country, string Code, bool Ambiguous)[] ElsewhereCases =
    [
        ("10 Fictional Road", "London SW1A 9ZZ", "United Kingdom", "GB", false), ("Flat 3, 12 Sample Street", "Manchester M1 9ZZ", "United Kingdom", "GB", false),
        ("7 Sample Close", "Edinburgh EH1 1YZ", "UK", "GB", false), ("4 Sample Lane, St Helier", "Jersey JE2 3AB", "Jersey", "JE", false),
        ("14 Fictional Street", "Dublin D02 AF30", "Ireland", "IE", false), ("92 avenue des Exemples", "75008 Paris", "France", "FR", false),
        ("Musterstraße 12", "10115 Berlin", "Germany", "DE", false), ("Voorbeeldstraat 15", "1012 AB Amsterdam", "Netherlands", "NL", false),
        ("12 rue Exemple", "L-1111 Luxembourg", "Luxembourg", "LU", false), ("Beispielgasse 7", "1010 Wien", "Austria", "AT", true),
        ("Beispielstrasse 21", "8001 Zürich", "Switzerland", "CH", true), ("Calle Ejemplo 14", "28013 Madrid", "Spain", "ES", true),
        ("Rua Exemplo 25", "1000-001 Lisboa", "Portugal", "PT", false), ("Via Esempio 10", "00184 Roma RM", "Italy", "IT", false),
        ("Eksempelvej 12", "1050 København K", "Denmark", "DK", false), ("Exempelgatan 8", "111 22 Stockholm", "Sweden", "SE", false),
        ("Näidise tn 7", "10111 Tallinn", "Estonia", "EE", false), ("Parauga iela 12", "Rīga, LV-1050", "Latvia", "LV", false),
        ("ul. Przykładowa 15", "00-001 Warszawa", "Poland", "PL", false), ("Ukázková 12", "110 00 Praha 1", "Czech Republic", "CZ", true),
        ("Vzorová 8", "811 01 Bratislava", "Slovakia", "SK", true), ("Ulica primjera 10", "10000 Zagreb", "Croatia", "HR", true),
        ("Minta utca 6", "1051 Budapest", "Hungary", "HU", true), ("Strada Exemplu 21", "010011 București", "Romania", "RO", false),
        ("Av. Fictiva 45", "64000 Monterrey, N.L.", "Mexico", "MX", false), ("12 Example Street", "Sydney NSW 2000", "Australia", "AU", false),
    ];

    private static IEnumerable<(string Text, string Code, bool WithCountryLine, bool Ambiguous)> ElsewhereTexts() =>
        ElsewhereCases.SelectMany(c => new[]
        {
            (c.Street + " " + c.LastLine, c.Code, false, c.Ambiguous), (c.Street + ", " + c.LastLine, c.Code, false, c.Ambiguous), (c.Street + "\n" + c.LastLine, c.Code, false, c.Ambiguous),
            (c.Street + "\n" + c.LastLine + "\n" + c.Country, c.Code, true, false), (c.Street + ", " + c.LastLine + ", " + c.Country, c.Code, true, false),
        });

    // Never a wrong country: a reading is the text's own country, or (for a shared postcode form with no country line) no country, or no reading. exact: every text with unique
    // evidence must be read as its own country.
    private static void AssertNoHintCountries(bool exact)
    {
        foreach ((string text, string code, bool withLine, bool ambiguous) in ElsewhereTexts())
        {
            OperationStatus s = RuleAddressParser.TryParse(text, Region.Unknown, out ParsedAddress? a, out _);
            if (s == OperationStatus.Done)
            {
                Assert.True(a!.Country.IsUnknown || a.Country.Code == code, $"'{text}' was read as {a.Country}, expected {code}");
            }

            if (exact && !ambiguous && s == OperationStatus.Done)
            {
                Assert.True(a!.Country.Code == code, $"'{text}' was not read as {code}");
            }

            if (exact && s != OperationStatus.Done)
            {
                Assert.True(ambiguous && !withLine || code is "GB" or "IE" or "LV" or "LT" or "MT" or "IS", $"'{text}' was not read, expected {code}");
            }
        }
    }

    private static Tier1Model? LoadModel()
    {
        string? path = Environment.GetEnvironmentVariable("ONECONTACT_TIER1_MODEL");
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return null;
        }

        using FileStream stream = File.OpenRead(path);
        return Tier1Model.Load(stream);
    }

    /// <summary>The release build sets ONECONTACT_REQUIRE_MODELS so that a missing weights file fails the run instead of skipping its tests.</summary>
    [Fact]
    public void TheWeightsAreNamedWhenTheyAreRequired()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("ONECONTACT_REQUIRE_MODELS") == "1", "ONECONTACT_REQUIRE_MODELS is not set");
        Assert.True(File.Exists(Environment.GetEnvironmentVariable("ONECONTACT_TIER1_MODEL") ?? ""), "ONECONTACT_REQUIRE_MODELS is set but a weights file is not named or does not exist");
    }

    [Fact]
    public void AReferencedPackageRegistersItselfAndNamesItself()
    {
        Tier1Model.Register();
        Assert.Equal("RecursiveAI.OneContact.Models.Tier1", ContactModels.PackageId);
        Assert.NotNull(ContactModels.Address);
        Assert.NotNull(ContactModels.Name);
        Tier1Model.Register();
        Assert.Equal("RecursiveAI.OneContact.Models.Tier1", ContactModels.PackageId);
    }

    [Fact]
    public void ABuildWithoutWeightsSaysSo()
    {
        // A development build has no embedded weights; the message names the package and what was missing.
        if (typeof(Tier1Model).Assembly.GetManifestResourceStream("weights/tier1.onenlp") is not null)
        {
            return;
        }

        InvalidOperationException e = Assert.Throws<InvalidOperationException>(() => Tier1Model.Instance);
        Assert.Contains("RecursiveAI.OneContact.Models.Tier1", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheAddressRefusalNamesThePackageWhenNoModelIsRegistered()
    {
        Assert.Contains("RecursiveAI.OneContact.Models.Tier1", ReasonCode.AddressModelRequired.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTokenizerKeepsLineBreaksAsWordsAndCutsAtSpanEdges()
    {
        List<(int Start, int Length)> words = Tier1Tokenizer.Tokenize("12 Main St.\nAlbany, NY");
        Assert.Equal(["12", "Main", "St", ".", "\n", "Albany", ",", "NY"], words.Select(w => "12 Main St.\nAlbany, NY".Substring(w.Start, w.Length)));
        List<(int Start, int Length)> cut = Tier1Tokenizer.Tokenize("4B", [1]);
        Assert.Equal(2, cut.Count);
    }

    [Fact]
    public void TheModelLabelsAnAddressAndOffsetsIndexTheInput()
    {
        Tier1Model? model = LoadModel();
        Assert.SkipWhen(model is null, "ONECONTACT_TIER1_MODEL is not set");
        const string text = "Pat Morgan\n100 Broadway Apt 4\nNew York, NY 10001";
        IReadOnlyList<ModelSpan> spans = model!.Tag(text);
        Assert.NotEmpty(spans);
        foreach (ModelSpan s in spans)
        {
            Assert.InRange(s.Start, 0, text.Length - 1);
            Assert.InRange(s.End, s.Start + 1, text.Length);
            Assert.InRange(s.Confidence, 0f, 1f);
        }

        Assert.Contains(spans, s => s.Label == "postal-code" && text.Substring(s.Start, s.Length) == "10001");
    }

    [Fact]
    public void TheModelClassifiesNames()
    {
        Tier1Model? model = LoadModel();
        Assert.SkipWhen(model is null, "ONECONTACT_TIER1_MODEL is not set");
        Assert.Equal(NameClass.Person, model!.Analyze("Dr. Maria Garcia").Class);
        Assert.Equal(NameClass.Company, model.Analyze("Northwind Traders LLC").Class);
    }

    [Fact]
    public void TheEmbeddedWeightsLoadWhenThePackageWasBuiltWithThem()
    {
        Assert.SkipWhen(typeof(Tier1Model).Assembly.GetManifestResourceStream("weights/tier1.onenlp") is null, "built without weights");
        Tier1Model.Register();
        Assert.Equal(NameClass.Company, ContactModels.Name!.Analyze("Northwind Traders LLC").Class);
        Assert.Contains(ContactModels.Address!.Tag("100 Broadway, New York, NY 10001"), s => s.Label == "locality");
    }

    [Fact]
    public void TheModelIsDeterministic()
    {
        Tier1Model? model = LoadModel();
        Assert.SkipWhen(model is null, "ONECONTACT_TIER1_MODEL is not set");
        const string text = "742 Evergreen Terrace, Springfield, OR 97477";
        Assert.Equal(model!.Tag(text), model.Tag(text));
    }

    [Fact]
    public void ARefusedAddressIsReadThroughTheRegisteredPackage()
    {
        Tier1Model? model = LoadModel();
        Assert.SkipWhen(model is null, "ONECONTACT_TIER1_MODEL is not set");
        // Register the loaded copy the way the package does with its embedded weights.
        ContactModels.Register("RecursiveAI.OneContact.Models.Tier1", 99, model, model);
        Assert.Equal(System.Buffers.OperationStatus.Done, RuleAddressParser.TryParse("100 broadway new york ny 10001", default, out ParsedAddress? a, out ParseDetail d));
        Assert.True(a!.AdminArea?.Standard == "NY", string.Join("; ", model.Tag("100 broadway new york ny 10001").Select(x => x.Label + "@" + x.Start + "+" + x.Length)));
        Assert.Contains(d.Fields, f => f.Source == DecisionSource.Model && f.Confidence is > 0 and <= 1);
    }

    /// <summary>The Tier 1 weights know the United States and Canada only, so a postcode of any other country is not evidence of either: no hint never means a US reading.</summary>
    [Fact]
    public void NoHintNeverFallsThroughToTheUnitedStatesOrCanada()
    {
        Tier1Model? model = LoadModel();
        Assert.SkipWhen(model is null, "ONECONTACT_TIER1_MODEL is not set");
        // Registered under the package id, as the package does, so the Tier 1 package's own rule (it never reads a Tier 2 address) applies.
        ContactModels.Register(Tier1Model.PackageId, 1, model, model);
        Assert.Equal(Tier1Model.PackageId, ContactModels.PackageId);
        AssertNoHintCountries(exact: false);
        Assert.Equal(Region.Parse("GB"), RuleAddressParser.TryParse("10 Fictional Road\nLondon SW1A 9ZZ", Region.Unknown, out ParsedAddress? gb, out _) == OperationStatus.Done ? gb!.Country : Region.Unknown);
        Assert.True(RuleAddressParser.TryParse("4 Fictional Stree Birmingham B11 3LZ", Region.Unknown, out ParsedAddress? typo, out _) != OperationStatus.Done || typo!.Country.IsUnknown);
        Assert.Equal(Region.US, RuleAddressParser.TryParse("Pat Morgan\n100 Broadway Apt 4\nNew York, NY 10001", Region.Unknown, out ParsedAddress? us, out _) == OperationStatus.Done ? us!.Country : Region.Unknown);
    }
}
