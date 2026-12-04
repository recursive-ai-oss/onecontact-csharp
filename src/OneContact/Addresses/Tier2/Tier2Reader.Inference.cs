using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using RecursiveAI.OneContact.Addresses.Parsing;
using RecursiveAI.OneContact.Addresses.Standardization;

namespace RecursiveAI.OneContact.Addresses.Tier2;

// Country inference without a hint. Several countries write their postcodes alike (four digits: Belgium, Austria, Switzerland, Liechtenstein, Luxembourg, Denmark, Norway,
// Slovenia, Hungary; five: France, Germany, Spain, Italy, Croatia, Mexico, Finland, Estonia, Lithuania, Sweden), so the postcode alone does not name the country.
// The text is read once as each country that can read it; the country is chosen only when the words and letters of the text belong to exactly one of those countries.
// Nothing is guessed: with no evidence, or with evidence for two countries, the text is refused as before.
internal static partial class Tier2Reader
{
    // A trial read costs a full parse, so the text must at least hold a digit (every postcode has one) and be of address size.
    private const int MaxInferenceLength = 600;

    private static bool TryInfer(string text, ParseDetail failure, out ParsedAddress? address, out ParseDetail detail)
    {
        address = null;
        detail = failure;
        if (text.Length > MaxInferenceLength
            || !(failure.PrimaryReason.Equals(ReasonCode.AddressCountryUndetermined) || failure.PrimaryReason.Equals(ReasonCode.AddressNoLastLine)))
        {
            return false;
        }

        // "Main Street, Naas, Co. Kildare": an Irish last line with no postcode. Only the county marker or a Dublin postal district is evidence, and the reading is tried only for text that holds one.
        if (failure.PrimaryReason.Equals(ReasonCode.AddressNoLastLine) && MayBeIrishLine(text) && TryInferIrishLine(text, out address, out detail))
        {
            return true;
        }

        if (!text.AsSpan().ContainsAnyInRange('0', '9'))
        {
            return false;
        }

        // "Via Toledo 100, Napoli NA": a last line of locality and province code with no postcode. Only Italy reads such a line without a hint, and the code is the evidence.
        if (failure.PrimaryReason.Equals(ReasonCode.AddressNoLastLine) && TryInferProvinceLine(text, out address, out detail))
        {
            return true;
        }

        // Most text that reaches here is an address of the United States or Canada, which has no evidence of any country in it: the cheap look comes before the trial readings.
        if (!HasAnyEvidence(text))
        {
            return false;
        }

        List<(string Code, ParsedAddress Address, ParseDetail Detail)> readable = ReadCandidates(text);

        if (readable.Count == 0)
        {
            return false;
        }

        HashSet<string> chosen = Evidence(text, Universe(readable.Select(r => (r.Code, r.Address)), text), readable.ToDictionary(r => r.Code, r => ZoneOnlyDigit(r.Address, r.Code)));
        if (chosen.Count != 1)
        {
            return false;
        }

        string only = chosen.First();
        if (!readable.Exists(r => r.Code == only))
        {
            return false;
        }

        if (!LettersHold(text, only))
        {
            return false;
        }

        (string _, ParsedAddress found, ParseDetail foundDetail) = readable.First(r => r.Code == only);
        found.SourceText = text;
        found.Hint = Region.Unknown;
        address = found;
        detail = foundDetail;
        return true;
    }

    // A postcode written in a form only one country uses is evidence of that country by itself, whatever else the text holds (a street word the rules do not know, a missing
    // line break). The forms: the British postcode (UPU United Kingdom sheet: outward code, inward code of a digit and two letters; the area JE, GY or IM names Jersey, Guernsey
    // or the Isle of Man), the Irish Eircode (routing key and four characters, UPU Ireland sheet), the Dutch four digits and two letters, the Portuguese 1234-567, the Polish
    // 12-345, Andorra's AD500. A shared form (four or five digits alone) is not evidence and is never listed here.
    // The caller reads the text as that country and accepts the reading only when its postal code is the one found (see TryReadAsPostcodeCountry).
    // A written country name that is not the form's country settles nothing in the form's favour: the text is left to the readings that weigh the name.
    internal static bool LettersHoldFor(string text, string code) => LettersHold(text, code) && !EndsWithOtherCountry(text, code);

    internal static T2Country? CountryOf(string code) => T2Rules.Countries.TryGetValue(code, out T2Country? c) ? c : null;

    // The rules' reading of the text as the country a postcode form names. It is a trial read (the country is reported as inferred), and the caller checks that the postal code read is the form found.
    internal static OperationStatus TryReadAsPostcodeCountry(string text, string code, out ParsedAddress? address, out ParseDetail detail)
    {
        Reader trial = new(text, Region.Parse(code)) { Inferring = true };
        OperationStatus status = trial.Run(out address, out detail);
        if (address is not null)
        {
            address.SourceText = text;
            address.Hint = Region.Unknown;
        }

        return status;
    }

    internal static bool TryPostcodeFormCountry(string text, out string code, out SourceSpan form)
    {
        code = string.Empty;
        form = default;
        if (text.Length > MaxInferenceLength)
        {
            return false;
        }

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if ((i > 0 && char.IsAsciiLetterOrDigit(text[i - 1])) || !char.IsAsciiLetterOrDigit(c))
            {
                continue;
            }

            if (MatchPostcodeForm(text, i, out string? found, out int length))
            {
                code = found;
                form = new SourceSpan(i, length);
                return true;
            }
        }

        return false;
    }

    private static bool MatchPostcodeForm(string text, int i, [NotNullWhen(true)] out string? code, out int length)
    {
        code = null;
        length = 0;
        ReadOnlySpan<char> t = text.AsSpan(i);

        if (MatchLetterForms(t, out string? letterCode, out int letterLength))
        {
            (code, length) = (letterCode, letterLength);
            return code is not null;
        }

        if (MatchPolish(text, i, t, out string? polishCode, out int polishLength))
        {
            (code, length) = (polishCode, polishLength);
            return code is not null;
        }

        if (char.IsAsciiLetterUpper(t[0]))
        {
            // British: one or two letters, a digit, an optional digit or letter, an optional space, then a digit and two letters.
            int british = BritishLength(t);
            if (british > 0)
            {
                return BritishArea(t, british, out code, out length);
            }

            // Irish Eircode: routing key (letter, two digits, or D6W) and four characters, with an optional space between.
            if (IsEircodeLetter(t[0]) && t.Length >= 7 && char.IsAsciiDigit(t[1]) && (char.IsAsciiDigit(t[2]) || t[1] == '6' && t[2] == 'W'))
            {
                int k = 3;
                if (k < t.Length && t[k] == ' ')
                {
                    k++;
                }

                if (k + 4 <= t.Length && BoundedAt(t, k + 4))
                {
                    bool ok = true;
                    for (int j = k; j < k + 4; j++)
                    {
                        ok &= char.IsAsciiDigit(t[j]) || IsEircodeLetter(t[j]);
                    }

                    if (ok)
                    {
                        code = "IE";
                        length = k + 4;
                        return true;
                    }
                }
            }

            // Andorra: AD and three digits.
            if (t.StartsWith("AD", StringComparison.Ordinal) && t.Length >= 5 && char.IsAsciiDigit(t[2]) && char.IsAsciiDigit(t[3]) && char.IsAsciiDigit(t[4]) && BoundedAt(t, 5))
            {
                code = "AD";
                length = 5;
                return true;
            }

            return false;
        }

        // Dutch: four digits (not starting with 0), an optional space and two capital letters other than SA, SD and SS; not a two-letter word of a Romance language.
        if (t.Length >= 6 && t[0] is >= '1' and <= '9' && char.IsAsciiDigit(t[1]) && char.IsAsciiDigit(t[2]) && char.IsAsciiDigit(t[3]))
        {
            int k = t[4] == ' ' ? 5 : 4;
            if (k + 2 <= t.Length && char.IsAsciiLetterUpper(t[k]) && char.IsAsciiLetterUpper(t[k + 1]) && BoundedAt(t, k + 2))
            {
                string letters = t.Slice(k, 2).ToString();
                if (letters is not ("SA" or "SD" or "SS" or "NE" or "NW" or "SE" or "SW" or "NO" or "SO" or "DE" or "DI" or "DA" or "DO" or "EL" or "EN" or "ET" or "LA" or "LE" or "LO" or "AL" or "DU" or "UN"))
                {
                    code = "NL";
                    length = k + 2;
                    return true;
                }
            }

            // Portuguese: four digits, a hyphen and three digits.
            if (t.Length >= 8 && t[4] == '-' && char.IsAsciiDigit(t[5]) && char.IsAsciiDigit(t[6]) && char.IsAsciiDigit(t[7]) && BoundedAt(t, 8))
            {
                code = "PT";
                length = 8;
                return true;
            }
        }

        return false;
    }

    private static bool MatchLetterForms(ReadOnlySpan<char> t, out string? code, out int length)
    {
        code = null;
        length = 0;

        // Country letters and a dash before the digits (UPU sheets: Latvia LV-1050, Lithuania LT-01103, Luxembourg L-1111).
        if (t.StartsWith("LV-", StringComparison.Ordinal) && t.Length >= 7 && DigitsAt(t, 3, 4) && BoundedAt(t, 7))
        {
            (code, length) = ("LV", 7);
            return true;
        }

        if (t.StartsWith("LT-", StringComparison.Ordinal) && t.Length >= 8 && DigitsAt(t, 3, 5) && BoundedAt(t, 8))
        {
            (code, length) = ("LT", 8);
            return true;
        }

        if (t.StartsWith("L-", StringComparison.Ordinal) && t.Length >= 6 && DigitsAt(t, 2, 4) && BoundedAt(t, 6))
        {
            (code, length) = ("LU", 6);
            return true;
        }

        // Malta: three letters, a space and four digits (UPU Malta sheet: VLT 1117), the letters naming the locality; "BOX 1234" is a post office box.
        if (t.Length >= 8 && t[..3].ToString() is var letters && letters.All(char.IsAsciiLetterUpper) && letters is not ("BOX" or "PMB" or "NSW" or "VIC" or "QLD" or "TAS" or "ACT") && t[3] == ' ' && DigitsAt(t, 4, 4) && BoundedAt(t, 8))
        {
            (code, length) = ("MT", 8);
            return true;
        }

        return false;
    }

    private static bool DigitsAt(ReadOnlySpan<char> t, int start, int count)
    {
        for (int i = start; i < start + count; i++)
        {
            if (!char.IsAsciiDigit(t[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool MatchPolish(string text, int i, ReadOnlySpan<char> t, out string? code, out int length)
    {
        code = null;
        length = 0;
        // Polish: two digits, a hyphen and three digits, not the end of a longer run of digits and hyphens ("10-12-345").
        if (t.Length >= 6 && char.IsAsciiDigit(t[0]) && char.IsAsciiDigit(t[1]) && t[2] == '-' && char.IsAsciiDigit(t[3]) && char.IsAsciiDigit(t[4]) && char.IsAsciiDigit(t[5]) && BoundedAt(t, 6)
            && !(i > 0 && text[i - 1] == '-') && !(6 < t.Length && t[6] == '-'))
        {
            code = "PL";
            length = 6;
            return true;
        }

        return false;
    }

    private static bool BoundedAt(ReadOnlySpan<char> t, int n) => n >= t.Length || !char.IsAsciiLetterOrDigit(t[n]);

    private static int BritishLength(ReadOnlySpan<char> t)
    {
        int n = 0;
        while (n < 2 && n < t.Length && char.IsAsciiLetterUpper(t[n]))
        {
            n++;
        }

        if (n == 0 || n >= t.Length || !char.IsAsciiDigit(t[n]))
        {
            return 0;
        }

        n++;
        for (int extra = 1; extra >= 0; extra--)
        {
            int k = n;
            if (extra == 1)
            {
                if (k < t.Length && (char.IsAsciiDigit(t[k]) || char.IsAsciiLetterUpper(t[k])))
                {
                    k++;
                }
                else
                {
                    continue;
                }
            }

            int j = k < t.Length && t[k] == ' ' ? k + 1 : k;
            if (j + 3 <= t.Length && char.IsAsciiDigit(t[j]) && IsInwardLetter(t[j + 1]) && IsInwardLetter(t[j + 2]) && (j + 3 == t.Length || !char.IsAsciiLetterOrDigit(t[j + 3])))
            {
                return j + 3;
            }
        }

        return 0;
    }

    private static bool IsInwardLetter(char c) => char.IsAsciiLetterUpper(c) && c is not ('C' or 'I' or 'K' or 'M' or 'O' or 'V');

    private static bool IsEircodeLetter(char c) => c is 'A' or 'C' or 'D' or 'E' or 'F' or 'H' or 'K' or 'N' or 'P' or 'R' or 'T' or 'V' or 'W' or 'X' or 'Y';

    // The postcode area (its leading letters) must be one Royal Mail issues; the table says which of the crown dependencies, if any, it belongs to.
    private static bool BritishArea(ReadOnlySpan<char> t, int end, out string? code, out int length)
    {
        length = end;
        code = null;
        int letters = 0;
        while (letters < t.Length && char.IsAsciiLetterUpper(t[letters]))
        {
            letters++;
        }

        if (letters is 0 or > 2 || !T2Rules.UkAreas.TryGetValue(t[..letters].ToString(), out string? country))
        {
            return false;
        }

        code = country;
        return true;
    }

    // The countries that can read the text, each with its reading: a trial read per candidate country, minus the readings that are plainly another country's text.
    private static List<(string Code, ParsedAddress Address, ParseDetail Detail)> ReadCandidates(string text)
    {
        List<(string Code, ParsedAddress Address, ParseDetail Detail)> readable = [];
        foreach (string code in T2Rules.TrialCountries)
        {
            Reader trial = new(text, Region.Parse(code)) { Inferring = true };
            if (trial.Run(out ParsedAddress? read, out ParseDetail readDetail) == OperationStatus.Done && read is not null && read.Country == Region.Parse(code)
                && !EndsWithOtherCountry(text, code) && ZoneAllows(read, code) && !LeavesAdminCode(read, code) && !LooksDutch(read, code) && !LocalityStartsWithDigit(read))
            {
                readable.Add((code, read, readDetail));
            }
        }

        // Swedish postcodes are written with a space after the third digit (UPU Sweden sheet); five digits without it are as likely Finnish, where Swedish-speaking municipalities
        // (Aland, Nyland, Ostrobothnia) write Swedish street names, so such a text is not read as Swedish.
        readable.RemoveAll(r => r.Code == "SE" && r.Address.PostalCode is { } p && !p.Text.Contains(' ', StringComparison.Ordinal));

        // A reading that left a province or canton code in the locality loses to one that took it as the admin area, and a four-digit postcode followed by two capital
        // letters in a locality is a Dutch postcode, not a Belgian town (the text is then refused rather than read as the wrong country).
        HashSet<string> taken = [.. readable.Where(r => r.Address.AdminArea is not null).Select(r => r.Address.AdminArea!.Value.Text)];
        readable.RemoveAll(r => r.Address.AdminArea is null && LastWord(r.Address.Locality) is { } word && word.Length == 2 && taken.Contains(word));

        // A country that cannot write the letters or the words of the text is not a candidate.
        readable.RemoveAll(r => !LettersHold(text, r.Code));

        return readable;
    }

    // The cheap look before the Irish trial read: "Co." or "County" as a word, or Dublin followed by a district number.
    private static bool MayBeIrishLine(string text)
    {
        foreach ((string key, bool _, bool _) in Words(text))
        {
            foreach (string part in key.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (part is "CO" or "COUNTY" or "DUBLIN")
                {
                    if (part != "CO" || text.Contains("Co.", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    // UPU Ireland sheet: Irish addresses without an Eircode end in the post town and "CO. CORK", or in a Dublin postal district ("DUBLIN 8"). Nobody else writes either, so with the
    // county marker or the district present the Irish reading is the text's country; a bare town name is never enough, as with a hint it would be the only evidence.
    private static bool TryInferIrishLine(string text, out ParsedAddress? address, out ParseDetail detail)
    {
        address = null;
        detail = default!;
        Reader trial = new(text, Region.Parse("IE"));
        if (trial.Run(out ParsedAddress? read, out ParseDetail readDetail) != OperationStatus.Done || read is not { PostalCode: null } || read.Country != Region.Parse("IE") || !LettersHold(text, "IE"))
        {
            return false;
        }

        // "CO" with no period is Colorado in a United States address: only "Co." and "County" are markers.
        bool county = read.AdminArea is { } admin && admin.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [var marker, ..]
            && (marker.StartsWith("Co.", StringComparison.OrdinalIgnoreCase) || marker.Equals("County", StringComparison.OrdinalIgnoreCase));
        bool district = read.Locality is { } place && T2Rules.Key(place.Text).StartsWith("DUBLIN ", StringComparison.Ordinal);
        if (!county && !district)
        {
            return false;
        }

        read.SourceText = text;
        read.Hint = Region.Unknown;
        address = read;
        detail = readDetail;
        return true;
    }

    private static bool TryInferProvinceLine(string text, out ParsedAddress? address, out ParseDetail detail)
    {
        address = null;
        detail = default!;
        Reader trial = new(text, Region.Parse("IT")) { Inferring = true };
        if (trial.Run(out ParsedAddress? read, out ParseDetail readDetail) != OperationStatus.Done || read is not { PostalCode: null, AdminArea: not null } || read.Country != Region.Parse("IT") || !LettersHold(text, "IT"))
        {
            return false;
        }

        read.SourceText = text;
        read.Hint = Region.Unknown;
        address = read;
        detail = readDetail;
        return true;
    }

    // Whether the text can be written in the country: every letter outside Latin-1 belongs to its language, and every word the tables know as a word of some language
    // (a street type such as rue, calle, Strasse, straat) is a word of a language the country writes. A text with a letter or a word the country does not use is not its text.
    private static bool LettersHold(string text, string code)
    {
        InferenceTables.Instance.Letters.TryGetValue(code, out string? own);
        foreach (char raw in text)
        {
            if ((raw >= 'Ā' || raw == 'ß') && char.IsLetter(raw) && (own is null || !own.Contains(char.ToLowerInvariant(raw), StringComparison.Ordinal)))
            {
                return false;
            }
        }

        return !T2Rules.Countries.TryGetValue(code, out T2Country? country) || LanguagesHold(text, country);
    }

    // A word of a street type, a unit or a place that only some language writes (t2-inference.tsv) says the text is in that language; the country must write one of the languages
    // that own the word. A word owned by several languages (a Dutch and a German ending, say) is held by any of them.
    private static bool LanguagesHold(string text, T2Country country)
    {
        foreach (HashSet<string> owners in WordsOf(text).Owners)
        {
            if (!owners.Overlaps(country.Languages))
            {
                return false;
            }
        }

        return true;
    }

    // Whether the text has a letter, a word or a postcode zone that any country's evidence lists.
    private static bool HasAnyEvidence(string text)
    {
        // A province in parentheses ("28013 Madrid (Madrid)") is read as the admin area by the Spanish reading, which is evidence in itself.
        if (text.Contains('(', StringComparison.Ordinal))
        {
            return true;
        }

        foreach (char raw in text)
        {
            if ((raw >= 'Ā' || raw == 'ß') && char.IsLetter(raw))
            {
                return true;
            }
        }

        for (int i = 0; i + 5 < text.Length; i++)
        {
            if (text[i] == '0' && char.IsAsciiDigit(text[i + 1]) && char.IsAsciiDigit(text[i + 2]) && text[i + 3] == ' ' && char.IsAsciiDigit(text[i + 4]) && char.IsAsciiDigit(text[i + 5])
                && (i == 0 || !char.IsAsciiDigit(text[i - 1])))
            {
                return true;
            }
        }

        foreach ((string key, bool numberAfter, bool numberBefore) in Words(text))
        {
            foreach (string part in key.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (InferenceTables.Instance.SupportsAny(part, numberAfter, numberBefore))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // The countries a text may be: those that read it and every other country that writes a postcode in the same shape (four digits, five digits, three and two). A reader
    // can fail on text that is fine (a country's own odd line), so evidence is weighed against all the countries sharing the form, not only the ones that read it.
    private static List<string> Universe(IEnumerable<(string Code, ParsedAddress Address)> readable, string text)
    {
        List<(string Code, ParsedAddress Address)> reads = [.. readable];
        HashSet<string> codes = new(reads.Select(r => r.Code), StringComparer.Ordinal);
        foreach ((string _, ParsedAddress address) in reads)
        {
            string shape = address.PostalCode is { } pc ? new string([.. pc.Standard.Select(c => char.IsAsciiDigit(c) ? 'd' : c)]) : string.Empty;
            foreach (T2Country country in T2Rules.Countries.Values)
            {
                bool sameShape = shape switch
                {
                    "dddd" => country.Postcode == PostcodeForm.FourDigits,
                    "ddddd" => country.Postcode == PostcodeForm.FiveDigits,
                    "ddd dd" => country.Postcode is PostcodeForm.Swedish or PostcodeForm.ThreeTwoDigits,
                    _ => false,
                };
                if (sameShape && !(country.Code is "GP" or "MQ" or "GF" or "RE" or "YT"))
                {
                    codes.Add(country.Code);
                }
            }
        }

        // A country whose alphabet cannot write a letter of the text is not a candidate, so its words and letters cannot count against the countries that can.
        codes.RemoveWhere(code => !LettersHold(text, code));
        return [.. codes];
    }

    // The last word of a locality field, or null.
    private static string? LastWord(ParsedAddressField? locality) =>
        locality is { } l ? l.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() : null;

    // The text ends with the name of a country other than the one read ("... Slovenska republika" read as Slovenia): the name decides, so the other readings are not trials.
    private static bool EndsWithOtherCountry(string text, string code)
    {
        string[] words = T2Rules.Key(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int n = Math.Min(T2Rules.MaxCountryWords, words.Length - 1); n >= 1; n--)
        {
            if (T2Rules.CountryNames.TryGetValue(string.Join(' ', words.Skip(words.Length - n)), out string? named) && named != code)
            {
                return true;
            }
        }

        return false;
    }

    // Czech postcodes start with 1 to 7 and Slovak ones with 0, 8 or 9 (the first digit names the region of the former Czechoslovakia): a reading whose postcode starts otherwise is wrong.
    private static bool ZoneAllows(ParsedAddress read, string code)
    {
        if (read.PostalCode is not { } pc || !InferenceTables.Instance.Zones.TryGetValue(code, out string? zone))
        {
            return true;
        }

        char first = pc.Standard.FirstOrDefault(char.IsAsciiDigit);
        return zone.Contains(first, StringComparison.Ordinal);
    }

    // Structural evidence a reading carries by itself: a Spanish province named in the text whose own two digits open the postcode (UPU Spain sheet, province list) is a Spanish
    // text, and a Slovak postcode opens with a digit no Czech one does (the zone table).
    private static bool ZoneOnlyDigit(ParsedAddress read, string code) =>
        code == "ES" && read.AdminArea is { Rule: "upu-spain-province" } ||
        read.PostalCode is { } pc && InferenceTables.Instance.ZoneOnly.TryGetValue(code, out string? only) && pc.Text.Contains(' ', StringComparison.Ordinal) && pc.Standard.FirstOrDefault(char.IsAsciiDigit) is var first && only.Contains(first, StringComparison.Ordinal);

    // Four digits and two capital letters ("4261 BK") are a Dutch postcode: a reading of another country that took the letters for the locality is not one.
    private static bool LooksDutch(ParsedAddress read, string code) =>
        code != "NL" && read.PostalCode is { Standard: { Length: 4 } } && read.Locality is { Text: { Length: 2 } letters } && letters.All(char.IsAsciiLetterUpper);

    // A locality never begins with a digit: "110 00 Praha" read with a three-digit postcode (Iceland's form) leaves "00 Praha" as the locality, which is the Czech or Slovak
    // postcode's second half, so that reading is another country's text read wrongly.
    private static bool LocalityStartsWithDigit(ParsedAddress read) =>
        read.Locality is { Text.Length: > 0 } locality && char.IsAsciiDigit(locality.Text[0]);

    // A locality that ends in a parenthesised or capital two-letter Italian province code, in a reading that is not Italian: the code was left in the locality.
    private static bool LeavesAdminCode(ParsedAddress read, string code)
    {
        if (code is "IT" or "SM" or "VA" || read.AdminArea is not null || LastWord(read.Locality) is not { } word)
        {
            return false;
        }

        string bare = word.Trim('(', ')');
        bool parenthesised = bare.Length < word.Length;
        return bare.Length == 2 && (parenthesised || bare.All(char.IsAsciiLetterUpper)) && T2Rules.ItProvinces.Contains(bare.ToUpperInvariant());
    }

    // The countries among <paramref name="readable"/> that have evidence in the text which no other of them has.
    private static HashSet<string> Evidence(string text, List<string> readable, Dictionary<string, bool> zoneVotes)
    {
        HashSet<string> voted = new(StringComparer.Ordinal);
        InferenceTables tables = InferenceTables.Instance;

        // Letters: a letter that only one of the countries uses.
        HashSet<char> seen = [];
        foreach (char raw in text)
        {
            if (!(raw >= '\u0100' || raw == 'ß') || !char.IsLetter(raw))
            {
                continue;
            }

            char c = char.ToLowerInvariant(raw);
            if (!seen.Add(c))
            {
                continue;
            }

            string? only = null;
            int users = 0;
            foreach (string code in readable)
            {
                if (tables.Letters.TryGetValue(code, out string? letters) && letters.Contains(c, StringComparison.Ordinal))
                {
                    only = code;
                    users++;
                }
            }

            if (users == 1)
            {
                voted.Add(only!);
            }
        }

        // Postcode zones: a first digit that only one of the countries uses (Slovakia's 0).
        foreach (string code in readable)
        {
            if (zoneVotes.TryGetValue(code, out bool zoneVote) && zoneVote)
            {
                voted.Add(code);
            }
        }

        // Words: whole words, word endings, abbreviations beside a number, and the places of a small country.
        foreach ((string key, bool numberAfter, bool numberBefore) in Words(text))
        {
            foreach (string part in key.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string? only = null;
                int users = 0;
                foreach (string code in readable)
                {
                    if (tables.Supports(code, part, numberAfter, numberBefore))
                    {
                        only = code;
                        users++;
                    }
                }

                if (users == 1)
                {
                    voted.Add(only!);
                }
            }
        }

        return voted;
    }

    // The words of the text in the form the tables use, each with whether a house number follows it right away ("g. 5", "tn 24": only spaces and a period between, no comma, and
    // at most four digits, so a postcode is not one) and whether a floor number precedes it ("3. sal").
    private static List<(string Key, bool NumberAfter, bool NumberBefore)> Words(string text) => WordsOf(text).Words;

    // Inference asks for the words of one text many times (every candidate country checks the languages of its words), so the last text's words, and the sets of
    // languages that own them, are kept for the thread. The answer depends on the text and the tables alone.
    private sealed class TextWords(string text, List<(string Key, bool NumberAfter, bool NumberBefore)> words, List<HashSet<string>> owners)
    {
        internal readonly string Text = text;
        internal readonly List<(string Key, bool NumberAfter, bool NumberBefore)> Words = words;
        internal readonly List<HashSet<string>> Owners = owners;
    }

    [ThreadStatic]
    private static TextWords? t_lastWords;

    private static TextWords WordsOf(string text)
    {
        if (t_lastWords is { } last && string.Equals(last.Text, text, StringComparison.Ordinal))
        {
            return last;
        }

        List<(string Key, bool NumberAfter, bool NumberBefore)> words = ReadWords(text);
        List<HashSet<string>> owners = [];
        foreach ((string key, bool numberAfter, bool numberBefore) in words)
        {
            foreach (string part in key.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (InferenceTables.Instance.LanguagesOf(part, numberAfter, numberBefore) is { } set)
                {
                    owners.Add(set);
                }
            }
        }

        return t_lastWords = new TextWords(text, words, owners);
    }

    private static List<(string Key, bool NumberAfter, bool NumberBefore)> ReadWords(string text)
    {
        List<(string, bool, bool)> words = [];
        int i = 0;
        while (i < text.Length)
        {
            if (!char.IsLetter(text[i]))
            {
                i++;
                continue;
            }

            int start = i;
            while (i < text.Length && (char.IsLetter(text[i]) || text[i] is '-' or '\'' or '\u2019' or '\u2013'))
            {
                i++;
            }

            int end = i;
            int after = end;
            if (after < text.Length && text[after] == '.')
            {
                after++;
            }

            while (after < text.Length && text[after] == ' ')
            {
                after++;
            }

            int digits = 0;
            while (after + digits < text.Length && char.IsAsciiDigit(text[after + digits]))
            {
                digits++;
            }

            bool numberAfter = digits is >= 1 and <= 4;
            int before = start - 1;
            while (before >= 0 && text[before] == ' ')
            {
                before--;
            }

            if (before >= 0 && text[before] == '.')
            {
                before--;
            }

            int floor = 0;
            while (before - floor >= 0 && char.IsAsciiDigit(text[before - floor]))
            {
                floor++;
            }

            words.Add((T2Rules.Key(text[start..end]), numberAfter, floor is >= 1 and <= 2));
        }

        return words;
    }

    private sealed class InferenceTables
    {
        internal static readonly InferenceTables Instance = new();

        private readonly Dictionary<string, HashSet<string>> _words = new(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> _marked = new(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> _after = new(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> _places = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _suffixes = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string[]> _languageOf = new(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> _langWords = new(StringComparer.Ordinal);
        private readonly List<(string Language, string Ending)> _langSuffixes = [];

        internal Dictionary<string, string> Letters { get; } = new(StringComparer.Ordinal);

        private readonly HashSet<string> _countries = new(StringComparer.Ordinal);

        internal Dictionary<string, string> Zones { get; } = new(StringComparer.Ordinal);

        internal Dictionary<string, string> ZoneOnly { get; } = new(StringComparer.Ordinal);

        private InferenceTables()
        {
            foreach (string[] r in RuleFile.Read("t2-inference.tsv"))
            {
                if (r[0] is not ("lang" or "langsuffix"))
                {
                    _countries.Add(r[1]);
                }

                switch (r[0])
                {
                    case "letters":
                        Letters[r[1]] = r[2];
                        break;
                    case "zone":
                        Zones[r[1]] = r[2];
                        break;
                    case "zoneonly":
                        ZoneOnly[r[1]] = r[2];
                        break;
                    case "language":
                        _languageOf[r[1]] = r[2].Split(',');
                        break;
                    case "lang":
                        Add(_langWords, r[1], r[2]);
                        break;
                    case "langsuffix":
                        _langSuffixes.Add((r[1], r[2]));
                        break;
                    case "word":
                        Add(_words, r[1], r[2]);
                        break;
                    case "marked":
                        Add(_marked, r[1], r[2]);
                        break;
                    case "after":
                        Add(_after, r[1], r[2]);
                        break;
                    case "place":
                        Add(_places, r[1], r[2]);
                        break;
                    case "suffix":
                        if (!_suffixes.TryGetValue(r[1], out List<string>? list))
                        {
                            list = [];
                            _suffixes[r[1]] = list;
                        }

                        list.Add(r[2]);
                        break;
                    default:
                        throw new InvalidDataException("t2-inference.tsv: unknown kind '" + r[0] + "'.");
                }
            }
        }

        private static void Add(Dictionary<string, HashSet<string>> map, string country, string word)
        {
            if (!map.TryGetValue(country, out HashSet<string>? set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                map[country] = set;
            }

            set.Add(word);
        }

        // Whether the word is, on its own, a street type or street ending of the country (Danish "Gade", "Vej"), as the evidence table lists them.
        internal bool IsStreetWord(string country, string key) =>
            _words.TryGetValue(country, out HashSet<string>? w) && w.Contains(key)
            || _suffixes.TryGetValue(country, out List<string>? ends) && ends.Contains(key);

        // The languages that own the word, or null when no table says the word belongs to a language. A country's own evidence words belong to the languages it writes
        // (or to those a "language" row names, for countries that write several and whose words are one language's: Belgian Dutch endings), and "lang" and "langsuffix"
        // rows name languages directly. Places and letters say nothing about a language, and an ending of fewer than four letters (Finnish tie, Danish vej) says nothing either:
        // it ends too many words of other languages (Dutch Retie).
        internal HashSet<string>? LanguagesOf(string key, bool numberAfter, bool numberBefore)
        {
            HashSet<string>? owners = null;
            foreach (string country in _countries)
            {
                bool word = _words.TryGetValue(country, out HashSet<string>? w) && w.Contains(key)
                    || numberAfter && _marked.TryGetValue(country, out HashSet<string>? m) && m.Contains(key)
                    || numberBefore && _after.TryGetValue(country, out HashSet<string>? f) && f.Contains(key)
                    || _suffixes.TryGetValue(country, out List<string>? ends) && ends.Exists(end => end.Length >= 4 && key.Length >= end.Length + 2 && key.EndsWith(end, StringComparison.Ordinal));
                if (!word || !T2Rules.Countries.TryGetValue(country, out T2Country? c))
                {
                    continue;
                }

                owners ??= new HashSet<string>(StringComparer.Ordinal);
                owners.UnionWith(_languageOf.TryGetValue(country, out string[]? own) ? own : c.Languages);
            }

            foreach ((string language, HashSet<string> words) in _langWords)
            {
                if (words.Contains(key))
                {
                    owners ??= new HashSet<string>(StringComparer.Ordinal);
                    owners.Add(language);
                }
            }

            foreach ((string language, string ending) in _langSuffixes)
            {
                if (key.Length >= ending.Length + 2 && key.EndsWith(ending, StringComparison.Ordinal))
                {
                    owners ??= new HashSet<string>(StringComparer.Ordinal);
                    owners.Add(language);
                }
            }

            return owners;
        }

        // Whether the word is a place name the country's rows list (a town of Estonia, a municipality of Liechtenstein).
        internal bool IsPlace(string country, string key) => _places.TryGetValue(country, out HashSet<string>? p) && p.Contains(key);

        // Whether the word is evidence for any country.
        internal bool SupportsAny(string key, bool numberAfter, bool numberBefore)
        {
            foreach (string country in _countries)
            {
                if (Supports(country, key, numberAfter, numberBefore))
                {
                    return true;
                }
            }

            return false;
        }

        // Whether the word is evidence for the country.
        internal bool Supports(string country, string key, bool numberAfter, bool numberBefore)
        {
            if (_words.TryGetValue(country, out HashSet<string>? w) && w.Contains(key))
            {
                return true;
            }

            if (_places.TryGetValue(country, out HashSet<string>? p) && p.Contains(key))
            {
                return true;
            }

            if (numberAfter && _marked.TryGetValue(country, out HashSet<string>? m) && m.Contains(key))
            {
                return true;
            }

            if (numberBefore && _after.TryGetValue(country, out HashSet<string>? f) && f.Contains(key))
            {
                return true;
            }

            if (_suffixes.TryGetValue(country, out List<string>? ends))
            {
                foreach (string end in ends)
                {
                    if (key.Length >= end.Length + 2 && key.EndsWith(end, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
