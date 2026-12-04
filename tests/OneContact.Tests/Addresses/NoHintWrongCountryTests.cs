using System.Buffers;
using RecursiveAI.OneContact.Addresses.Parsing;

namespace RecursiveAI.OneContact.Tests.Addresses;

/// <summary>
/// Without a hint the rules never read a text in a guessed country: what does not show the country is refused or returned without one. Each case is written for this
/// test; the shapes are the ones real pages produced.
/// </summary>
public class NoHintWrongCountryTests
{
    private static (OperationStatus Status, ParsedAddress? Address) Read(string text, string hint = "")
    {
        OperationStatus s = RuleAddressParser.TryParse(text, hint.Length == 0 ? Region.Unknown : Region.Parse(hint), out ParsedAddress? a, out _);
        return (s, a);
    }

    private static void AssertNotRead(string text)
    {
        (OperationStatus status, ParsedAddress? a) = Read(text);
        Assert.True(status != OperationStatus.Done || a is { Country.IsUnknown: true }, $"'{text}' was read as {a?.Country}");
    }

    // A reading in Mexico (or no reading) is fine; one in the United States or Canada is a wrong country.
    private static void AssertNotUsOrCanada(string text)
    {
        (OperationStatus status, ParsedAddress? a) = Read(text);
        Assert.True(status != OperationStatus.Done || a!.Country != Region.US && a.Country != Region.CA, $"'{text}' was read as {a?.Country}");
    }

    [Theory]
    [InlineData("1 Main Street, Springfield 22162")]
    [InlineData("Pärnu tn 1 Paide, Järvamaa 72711")]
    [InlineData("Parko str. 1, Plunge 90100")]
    [InlineData("Benito Juárez 100, Centro, Santa Catarina, Nuevo León, CP 66100")]
    public void AFiveDigitNumberWithoutAStateIsNotAZip(string text) => AssertNotUsOrCanada(text);

    [Theory]
    [InlineData("Av. Constitución 100, Centro, 64000 Monterrey, N.L.")]
    [InlineData("Calle Hidalgo 12, Centro, 22014 Tijuana, B.C.")]
    [InlineData("Valle Dorado S/N, Colonia Loma Linda, 21140 Mexicali, Baja California")]
    public void MexicanStatesAreNotAmericanOrCanadian(string text) => AssertNotUsOrCanada(text);

    [Fact]
    public void StatesProvincesAndPostalCodesStillShowTheCountry()
    {
        Assert.Equal(Region.US, Read("1 Main Street, Springfield, VA 22162").Address!.Country);
        Assert.Equal(Region.US, Read("1 Main Street, Springfield 22162, USA").Address!.Country);
        Assert.Equal(Region.CA, Read("29 Deer Park Way, Spruce Grove, Alberta").Address!.Country);
        Assert.Equal(Region.CA, Read("45 Oak Avenue, Vancouver, BC V6B 1A1").Address!.Country);
        Assert.Equal(Region.US, Read("1 Main Street, Springfield 22162", "US").Address!.Country);
    }

    [Fact]
    public void ACanadianPostalCodeOutweighsAFiveDigitHouseNumber()
    {
        (OperationStatus status, ParsedAddress? a) = Read("10000 Kingsway Ave, Edmonton, AB T5G 3J5");
        Assert.True(status != OperationStatus.Done || a!.Country == Region.CA);
    }

    [Theory]
    [InlineData("Musterweg 4, 97478 Knetzgau")]
    [InlineData("Muster Werbung GmbH, Seeweg 4, 97478 Knetzgau")]
    [InlineData("Calle 60 100 Fracc. Floresta, C.P. 97306 Mérida Yucatán")]
    public void OverseasRangePostcodeWithAGermanOrMexicanCueIsNotFrench(string text) => AssertNotRead(text);

    [Fact]
    public void OverseasRangePostcodeWithoutACueIsStillFrench() =>
        Assert.Equal(Region.Parse("FR"), Read("12 rue de la Paix, 97400 Saint-Denis").Address!.Country);

    [Fact]
    public void ARomanceArticleAfterAPostcodeIsTheLocalityNotDutchLetters()
    {
        AssertNotRead("Chemin du Moulin 1\n6980 LA ROCHE EN ARDENNE");
        Assert.Equal(Region.Parse("NL"), Read("Dorpsstraat 12, 1234 AB Amsterdam").Address!.Country);
        Assert.Equal(Region.Parse("NL"), Read("Adrianastraat 34\n6832 AM Arnhem").Address!.Country);
    }

    // A country code after the town is the country the text is from, not a state or province: Delaware, Newfoundland and Saskatchewan are also DE, NL and SK.
    [Theory]
    [InlineData("74821 Beispielstadt, DE")]
    [InlineData("Voorbeeldstraat 29, 1013RG Amsterdam, NL")]
    [InlineData("Ukázková 12, 92101 Piešťany, SK")]
    [InlineData("69121 Musterstadt\nDE")]
    public void ACountryCodeAfterAPostcodeFirstLastLineIsNotAStateOrProvince(string text) => AssertNotUsOrCanada(text);

    [Fact]
    public void AStateStillShowsTheCountryWithAZipAfterIt()
    {
        Assert.Equal(Region.US, Read("1 Main Street, Wilmington, DE 19801").Address!.Country);
    }

    // A postcode form only one country writes names it, with or without a country line, and a written country that disagrees with the form is not overridden by it.
    [Theory]
    [InlineData("10 Fictional Road\nLondon SW1A 9ZZ", "GB")]
    [InlineData("Flat 3, 12 Sample Street, Manchester M1 9ZZ", "GB")]
    [InlineData("10 Fictional Road, London SW1A 9ZZ, United Kingdom", "GB")]
    [InlineData("4 Sample Lane, St Helier, Jersey JE2 3AB", "JE")]
    [InlineData("14 Fictional Street, Dublin D02 AF30", "IE")]
    [InlineData("Voorbeeldstraat 15, 1012 AB Amsterdam", "NL")]
    [InlineData("Rua Exemplo 25, 1000-001 Lisboa", "PT")]
    [InlineData("ul. Przykładowa 15, 00-001 Warszawa", "PL")]
    public void AUniquePostcodeFormNamesTheCountry(string text, string code)
    {
        (OperationStatus status, ParsedAddress? a) = Read(text);
        Assert.Equal(OperationStatus.Done, status);
        Assert.Equal(Region.Parse(code), a!.Country);
    }

    [Theory]
    [InlineData("Beispielgasse 7, 1010 Wien")]
    [InlineData("Ukázková 12, 110 00 Praha 1")]
    public void ASharedPostcodeFormWithNoCountryLineStaysUndetermined(string text)
    {
        (OperationStatus status, ParsedAddress? a) = Read(text);
        Assert.True(status != OperationStatus.Done || a!.Country.IsUnknown, $"'{text}' was read as {a?.Country}");
    }

    [Fact]
    public void ACountryNameThatDisagreesWithTheFormIsNotOverridden()
    {
        (OperationStatus status, ParsedAddress? a) = Read("10 Fictional Road, London SW1A 9ZZ, Ireland");
        Assert.True(status != OperationStatus.Done || a!.Country != Region.Parse("GB"));
    }

    // The postcode is written as its authority writes it whatever the spacing of the input, with and without a hint (UPU sheets: UK "SW1A 9ZZ", Ireland "D02 AF30",
    // Netherlands "1013 RG", Malta "VLT 1117").
    [Theory]
    [InlineData("Kalverstraat 1, 1013RG Amsterdam", "NL", "1013 RG")]
    [InlineData("Kalverstraat 1\n1013rg Amsterdam", "NL", "1013 RG")]
    [InlineData("10 Fictional Road\nLondon SW1A9ZZ", "GB", "SW1A 9ZZ")]
    [InlineData("Flat 3, 12 Sample Street, Manchester M19ZZ", "GB", "M1 9ZZ")]
    [InlineData("4 Sample Lane, St Helier, Jersey JE23AB", "JE", "JE2 3AB")]
    [InlineData("9 Sample Road, St Peter Port, Guernsey GY11AA", "GG", "GY1 1AA")]
    [InlineData("3 Sample Terrace, Douglas, Isle of Man IM11AA", "IM", "IM1 1AA")]
    [InlineData("14 Fictional Street, Dublin D02AF30", "IE", "D02 AF30")]
    [InlineData("Rua Exemplo 25, 1000\u2013001 Lisboa", "PT", "1000-001")]
    [InlineData("ul. Przyk\u0142adowa 15, 00\u2013001 Warszawa", "PL", "00-001")]
    [InlineData("14 Triq l-E\u017Cempju, Valletta VLT1117", "MT", "VLT 1117")]
    [InlineData("Carrer Exemple 11, ad500 Andorra la Vella", "AD", "AD500")]
    public void ThePostcodeIsStandardizedWhateverItsSpacing(string text, string code, string postcode)
    {
        foreach (string hint in new[] { string.Empty, code })
        {
            (OperationStatus status, ParsedAddress? a) = Read(text, hint);
            Assert.Equal(OperationStatus.Done, status);
            Assert.Equal(Region.Parse(code), a!.Country);
            Assert.Equal(postcode, a.PostalCode!.Value.Standard);
            Assert.Contains(postcode, a.ToString(AddressStyle.Postal), StringComparison.Ordinal);
        }
    }
}
