using System.Buffers;
using RecursiveAI.OneContact.Addresses;
using RecursiveAI.OneContact.Addresses.Parsing;
using RecursiveAI.OneContact.Models;
using RecursiveAI.OneContact.Models.Superset;
using RecursiveAI.OneContact.Models.Tier1;

namespace RecursiveAI.OneContact.Models.Superset.Tests;

/// <summary>
/// The Tier 1 + Tier 2 package. Tests that need trained weights read them from the files named by ONECONTACT_MODELS_MODEL (the superset pipeline) and
/// ONECONTACT_TIER1_MODEL (the Tier 1 pipeline), and are skipped without them, so a development build still passes.
/// </summary>
public class SupersetTests
{
    private const string BritishRunOn = "58 Hordley Avenue Shrewsbury\nSY4 1AA";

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

    private static string? Path(string variable)
    {
        string? p = Environment.GetEnvironmentVariable(variable);
        return !string.IsNullOrEmpty(p) && File.Exists(p) ? p : null;
    }

    [Fact]
    public void ABuildWithoutWeightsNamesThePackage()
    {
        if (typeof(SupersetModel).Assembly.GetManifestResourceStream("weights/models.onenlp") is not null)
        {
            return;
        }

        InvalidOperationException e = Assert.Throws<InvalidOperationException>(() => SupersetModel.Instance);
        Assert.Contains("RecursiveAI.OneContact.Models", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRefusalNamesBothPackagesAndTheSupersetIsAboveTier1()
    {
        string description = ReasonCode.AddressModelRequired.Description;
        Assert.Contains("RecursiveAI.OneContact.Models.Tier1", description, StringComparison.Ordinal);
        Assert.Contains("RecursiveAI.OneContact.Models (", description, StringComparison.Ordinal);
        Assert.Equal("RecursiveAI.OneContact.Models", SupersetModel.PackageId);
    }

    /// <summary>The release build sets ONECONTACT_REQUIRE_MODELS so that a missing weights file fails the run instead of skipping its tests.</summary>
    [Fact]
    public void TheWeightsAreNamedWhenTheyAreRequired()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("ONECONTACT_REQUIRE_MODELS") == "1", "ONECONTACT_REQUIRE_MODELS is not set");
        Assert.True(File.Exists(Environment.GetEnvironmentVariable("ONECONTACT_MODELS_MODEL") ?? "") && File.Exists(Environment.GetEnvironmentVariable("ONECONTACT_TIER1_MODEL") ?? ""), "ONECONTACT_REQUIRE_MODELS is set but a weights file is not named or does not exist");
    }

    [Fact]
    public void NothingRegisteredTier1AloneThenTheSupersetThenBothInEitherOrder()
    {
        string? models = Path("ONECONTACT_MODELS_MODEL");
        string? tier1 = Path("ONECONTACT_TIER1_MODEL");
        Assert.SkipWhen(models is null || tier1 is null, "ONECONTACT_MODELS_MODEL and ONECONTACT_TIER1_MODEL are not set");

        // No package: the Tier 2 address stays refused (the rules keep their own reason for it).
        Assert.Null(ContactModels.PackageId);
        Assert.Equal(OperationStatus.InvalidData, RuleAddressParser.TryParse(BritishRunOn, Region.Parse("GB"), out _, out _));

        // Tier 1 alone: its weights know the United States and Canada only, so the Tier 2 address stays refused.
        using (FileStream s = File.OpenRead(tier1!))
        {
            Tier1Model t1 = Tier1Model.Load(s);
            ContactModels.Register(Tier1Model.PackageId, 1, t1, t1, t1);
        }

        Assert.Equal(Tier1Model.PackageId, ContactModels.PackageId);
        Assert.Equal(OperationStatus.InvalidData, RuleAddressParser.TryParse(BritishRunOn, Region.Parse("GB"), out _, out _));

        // The superset registered as well: it wins, and the Tier 2 address is read from its labels.
        using (FileStream s = File.OpenRead(models!))
        {
            SupersetModel m = SupersetModel.Load(s);
            ContactModels.Register(SupersetModel.PackageId, 2, m, m, m);
        }

        Assert.Equal(SupersetModel.PackageId, ContactModels.PackageId);
        Assert.Equal(OperationStatus.Done, RuleAddressParser.TryParse(BritishRunOn, Region.Parse("GB"), out ParsedAddress? read, out ParseDetail withBoth));
        Assert.Equal(Region.Parse("GB"), read!.Country);
        Assert.Equal("SY4 1AA", read.PostalCode!.Value.Standard);
        Assert.Contains(withBoth.Fields, f => f.Source == DecisionSource.Model);

        // Text the rules place in no country: the fields come back with the country left unknown (a five-digit postcode and no state is a ZIP, a
        // German or a Spanish postcode alike), never as a United States address.
        Assert.Equal(OperationStatus.Done, RuleAddressParser.TryParse("Museum Quartier Hof 3 12345 Musterstadt", Region.Unknown, out ParsedAddress? unknown, out ParseDetail unknownDetail));
        Assert.True(unknown!.Country.IsUnknown);
        Assert.True(unknown.Facts.HasFlag(AddressFacts.CountryUndetermined));
        Assert.False(unknown.Facts.HasFlag(AddressFacts.CountryInferred));
        Assert.Equal("12345", unknown.PostalCode!.Value.Text);
        Assert.NotEmpty(unknownDetail.Fields);

        // Registering Tier 1 again afterwards changes nothing: the most specific package wins whatever the order.
        using (FileStream s = File.OpenRead(tier1!))
        {
            Tier1Model t1 = Tier1Model.Load(s);
            ContactModels.Register(Tier1Model.PackageId, 1, t1, t1, t1);
        }

        Assert.Equal(SupersetModel.PackageId, ContactModels.PackageId);
    }

    /// <summary>
    /// With no hint the country is told from the content: a British, Irish, European or Australian address is never returned as a United States or Canadian one,
    /// whatever its postcode looks like to the model.
    /// </summary>
    [Fact]
    public void NoHintNeverFallsThroughToTheUnitedStatesOrCanada()
    {
        string? models = Path("ONECONTACT_MODELS_MODEL");
        Assert.SkipWhen(models is null, "ONECONTACT_MODELS_MODEL is not set");
        using FileStream s = File.OpenRead(models!);
        SupersetModel m = SupersetModel.Load(s);
        using IDisposable scope = ContactModels.Use(m, m, m);
        AssertNoHintCountries(exact: true);

        // A British postcode on a street the rules cannot read: the postcode form names Great Britain and the model's labels fill the fields.
        foreach (string text in new[] { "4 Fictional Stree Birmingham B11 3LZ", "4 Fictional Stree\nBirmingham B11 3LZ", "4 Fictional Stree, Birmingham B11 3LZ, United Kingdom", "Flat 2 26 Sample Wy Salisbury England SP2 8TE" })
        {
            Assert.Equal(OperationStatus.Done, RuleAddressParser.TryParse(text, Region.Unknown, out ParsedAddress? a, out ParseDetail d));
            Assert.Equal(Region.Parse("GB"), a!.Country);
            Assert.NotEmpty(d.Fields);
            Assert.True(PostalAddress.TryParse(text, out PostalAddress p) && p.Country == Region.Parse("GB"), text);
        }

        // Shared forms stay undetermined: five digits alone are a ZIP, a German or a Spanish postcode alike.
        Assert.Equal(OperationStatus.Done, RuleAddressParser.TryParse("Museum Quartier Hof 3 12345 Musterstadt", Region.Unknown, out ParsedAddress? shared, out _));
        Assert.True(shared!.Country.IsUnknown);

        // A state and ZIP still show an American address.
        Assert.Equal(Region.US, RuleAddressParser.TryParse("Pat Morgan\n100 Broadway Apt 4\nNew York, NY 10001", Region.Unknown, out ParsedAddress? us, out _) == OperationStatus.Done ? us!.Country : Region.Unknown);
    }

    /// <summary>
    /// A postcode the model labelled is written as the authority writes it, like one the rules found: the model's span keeps the text as written, the standardized
    /// field and the rendering do not.
    /// </summary>
    [Fact]
    public void AModelReadPostcodeIsStandardizedLikeARulesRead()
    {
        string? models = Path("ONECONTACT_MODELS_MODEL");
        Assert.SkipWhen(models is null, "ONECONTACT_MODELS_MODEL is not set");
        using FileStream s = File.OpenRead(models!);
        SupersetModel m = SupersetModel.Load(s);
        using IDisposable scope = ContactModels.Use(m, m, m);
        foreach ((string text, string hint, string code, string postcode) in new[]
        {
            ("1013RG Amsterdam", "", "NL", "1013 RG"), ("1013RG Amsterdam", "NL", "NL", "1013 RG"), ("1013 RG Amsterdam", "", "NL", "1013 RG"),
            ("4 Fictional Stree Birmingham B113LZ", "", "GB", "B11 3LZ"), ("4 Fictional Stree Birmingham B113LZ", "GB", "GB", "B11 3LZ"),
            ("Rua Exemplo 25, 1000 - 001 Lisboa", "PT", "PT", "1000-001"), ("ul. Przyk\u0142adowa 15, 00 - 001 Warszawa", "PL", "PL", "00-001"),
        })
        {
            Assert.Equal(OperationStatus.Done, RuleAddressParser.TryParse(text, hint.Length == 0 ? Region.Unknown : Region.Parse(hint), out ParsedAddress? a, out ParseDetail d));
            Assert.Equal(Region.Parse(code), a!.Country);
            Assert.Equal(postcode, a.PostalCode!.Value.Standard);
            Assert.Contains(postcode, a.ToString(AddressStyle.Postal), StringComparison.Ordinal);
            Assert.Contains(d.Fields, f => f.Name == "postal-code" && f.Source == DecisionSource.Model);
        }
    }
}
