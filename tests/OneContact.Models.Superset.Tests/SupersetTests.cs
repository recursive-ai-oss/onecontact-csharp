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

    // One fictitious street on a real postcode form per group of countries, written run-on, with commas and on two lines, with no country hint.
    private static readonly (string Street, string LastLine)[] ElsewhereCases =
    [
        ("4 Fictional Stree", "Birmingham B11 3LZ"), ("Flat 2 26 Sample Wy", "Salisbury SP2 8TE"), ("14 Fictional Street", "Dublin D02 AF30"), ("4 Sample Lane", "Jersey JE2 3AB"),
        ("92 avenue des Exemples", "75008 Paris"), ("Musterstraße 12", "10115 Berlin"), ("Voorbeeldstraat 15", "1012 AB Amsterdam"), ("Beispielstrasse 21", "8001 Zürich"),
        ("Calle Ejemplo 14", "28013 Madrid"), ("Rua Exemplo 25", "1000-001 Lisboa"), ("Via Esempio 10", "00184 Roma RM"), ("14 Triq l-Eżempju", "Valletta VLT 1117"),
        ("Eksempelvej 12", "1050 København K"), ("Exempelgatan 8", "111 22 Stockholm"), ("Näidise tn 7", "10111 Tallinn"), ("Parauga iela 12", "Rīga, LV-1050"),
        ("Pavyzdžio g. 9", "Vilnius LT-01103"), ("ul. Przykładowa 15", "00-001 Warszawa"), ("Ukázková 12", "110 00 Praha 1"), ("Vzorová 8", "811 01 Bratislava"),
        ("Ulica primjera 10", "10000 Zagreb"), ("Minta utca 6", "1051 Budapest"), ("Strada Exemplu 21", "010011 București"), ("Av. Fictiva 45", "64000 Monterrey, N.L."),
        ("12 Example Street", "Sydney NSW 2000"),
    ];

    private static IEnumerable<string> ElsewhereTexts() =>
        ElsewhereCases.SelectMany(c => new[] { c.Street + " " + c.LastLine, c.Street + ", " + c.LastLine, c.Street + "\n" + c.LastLine });

    private static void AssertNeverUsOrCanada()
    {
        foreach (string text in ElsewhereTexts())
        {
            OperationStatus s = RuleAddressParser.TryParse(text, Region.Unknown, out ParsedAddress? a, out _);
            Assert.True(s != OperationStatus.Done || a!.Country != Region.US && a.Country != Region.CA, $"'{text}' was read as {a?.Country}");
            Assert.False(PostalAddress.TryParse(text, out PostalAddress p) && (p.Country == Region.US || p.Country == Region.CA), $"'{text}' was parsed as a United States or Canada address");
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
        AssertNeverUsOrCanada();

        // A British postcode on a street the rules cannot read alone is not American: the fields come back, with no country.
        Assert.Equal(OperationStatus.Done, RuleAddressParser.TryParse("4 Fictional Stree Birmingham B11 3LZ", Region.Unknown, out ParsedAddress? a, out _));
        Assert.NotEqual(Region.US, a!.Country);

        // A state and ZIP still show an American address.
        Assert.Equal(Region.US, RuleAddressParser.TryParse("Pat Morgan\n100 Broadway Apt 4\nNew York, NY 10001", Region.Unknown, out ParsedAddress? us, out _) == OperationStatus.Done ? us!.Country : Region.Unknown);
    }
}
