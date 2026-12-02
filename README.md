# OneContact

Contact data for .NET.

A clean-room library for .NET 10 with no native code and no network, NativeAOT and trim clean. It turns one value of a known kind (a phone number, an email address, a web address, a postal address, a person's name, a company name) into its canonical form, a versioned comparison key, flags, and offsets back into the input. A second package finds those values in web pages and free text and groups them into person and organization records.

- **Phones** for every region: parse, validate, number type, every format, an as-you-type formatter, a matcher with leniency levels, short numbers, example numbers. Geocoder, carrier and time-zone mappers in an add-on.
- **Email** (RFC 5322, RFC 6531, IDNA domains) with provider-aware keys and role, free-provider and disposable flags.
- **Web addresses**: WHATWG URL and the Public Suffix List, tracking parameters removed.
- **Addresses**: a structural layer for every country (fields, layout, required fields, postcode patterns), and full free-text parsing, standardization to the national postal authority's style, validation and expansion for the United States, Canada, Mexico, Australia, the United Kingdom and Crown dependencies, the Latin-script countries of the EU, Switzerland, Norway, Iceland, Liechtenstein and the small European states.
- **Names**: Western-pattern person names (titles, suffixes, particles, order, several people in one string, casing restoration) and company names with ISO 20275 legal forms.
- **Extraction**: people, organizations, addresses, phones, emails and websites from pages (JSON-LD, microdata, RDFa Lite, h-card, `mailto:`/`tel:`, `<address>`, visible text) and from plain text.

Everything runs offline. Nothing in the packages opens a socket, resolves a name or downloads a file. The library keeps no state about what you parse, and `CultureInfo` never changes a result.

## Packages

All packages share one version.

| Package | Depends on | Contents |
|---|---|---|
| `RecursiveAI.OneContact` | the .NET base class library only | The value types, `Contacts`, keys and flags, JSON converters; phones, email, web addresses, addresses (structural layer for every country; rules for the Tier 1 and Tier 2 countries), names and companies |
| `RecursiveAI.OneContact.Phones.Geo` | core | Geocoder, carrier and time-zone mappers for phone numbers |
| `RecursiveAI.OneContact.Extraction` | core, OneHtml | `ContactExtractor`: markup readers, visible-text reading, obfuscation decoding, records, site merge |
| `RecursiveAI.OneContact.Models.Tier1` | core, OneNLP, OneModel | Trained models for the United States and Canada: an address-field head, a name head and a contact-span head on one small shared encoder (about 10 MB) |
| `RecursiveAI.OneContact.Models` | core, OneNLP, OneModel | The same heads for the United States, Canada, Mexico, Australia, the United Kingdom and the Latin-script countries of Europe (about 23 MB) |
| `RecursiveAI.OneContact.Models.Accurate` | core, OneNLP, OneModel, the OneNLP distilled multilingual encoder | The same heads over a larger multilingual encoder, for contact details in running text (about 10 MB of heads plus the 136 MB encoder package) |

The rules read what is certain (phone metadata, postcode patterns, region names, authority abbreviations, legal forms, titles, line structure) and say so in `ParseDetail`. They never read a text in the wrong country and never print a value the text does not contain. Text they cannot read is refused with a reason: when only a trained model could fill a field, the reason names the package that does so; when the country cannot be told, `address.country-undetermined` asks you to give one.

### Model packages

```
dotnet add package RecursiveAI.OneContact.Models
```

Reference one model package next to `RecursiveAI.OneContact` and nothing else changes in your code: the package registers itself, the parsers ask it only for what the rules leave open, and a model never overrules a rule hit. `ParseDetail` says for each field whether a rule or the model decided it. The weights are embedded in the package's assembly, so there is no download and no file to ship, and the package works in NativeAOT and trimmed applications. Models run on OneNLP and OneModel in managed code.

- `RecursiveAI.OneContact.Models.Tier1` covers the United States and Canada. `RecursiveAI.OneContact.Models` covers those and the other countries with full address support; when both are referenced the larger one is used.
- `RecursiveAI.OneContact.Models.Accurate` reads contact details in running text with a larger encoder. Extraction reads only rules and markup (a span model never adds fields), and the fast-tier package serves address and name normalization.
- Without a model package, text only a model could read is refused with `address.model-required`, which names the package to add.
- The registers, name lists and other data the weights were trained on, with their licences, are in each package's `PROVENANCE.md` and `THIRD-PARTY-NOTICES.md`. `RecursiveAI.OneContact.Models` and `.Accurate` were trained in part on OpenStreetMap addresses: © OpenStreetMap contributors, ODbL 1.0.

Details: [docs/models.md](docs/models.md), [docs/models-superset.md](docs/models-superset.md), [docs/models-accurate.md](docs/models-accurate.md).

## Quick start

```
dotnet add package RecursiveAI.OneContact
```

The program below is [samples/OneContact.QuickStart](samples/OneContact.QuickStart/Program.cs), built with the solution and run before each release, so what you read here compiles.

```csharp
using RecursiveAI.OneContact;

// Phones: national input needs a region; international input does not.
PhoneNumber phone = PhoneNumber.Parse("(202) 456-1111", Region.US);
Console.WriteLine($"{phone.E164} | {phone.Format(PhoneFormat.International)} | {phone.Format(PhoneFormat.National)} | {phone.Type} | valid={phone.IsValid}");
Console.WriteLine(PhoneNumber.TryParse("2024561111", out _) ? "parsed" : "a national number without a region is refused");

// Email: the canonical form keeps what the standard keeps; the key is the aggressive, versioned form.
EmailAddress email = EmailAddress.Parse("\"J. Smith\" <J.Smith+crm@GoogleMail.com>");
Console.WriteLine($"{email.Canonical} | key {email.Key} | {email.Flags}");

// Web addresses: WHATWG URL, IDNA and the Public Suffix List.
WebAddress web = WebAddress.Parse("www.Example.com/?utm_source=x");
Console.WriteLine($"{web.Canonical} | {web.RegistrableDomain} | key {web.Key} | {web.Flags}");

// Addresses: parse free text, write it back in the postal authority's style, validate its structure.
PostalAddress address = PostalAddress.Parse("1 main street apt 4, springfield, va 22162");
Console.WriteLine($"{address.Country.Code} | {address.Locality} | {address.PostalCode} | {address.Coverage}");
Console.WriteLine(address.ToString(AddressStyle.Postal, AddressLayout.SingleLine));
Console.WriteLine(address.ToString(AddressStyle.Display, AddressLayout.SingleLine));
Console.WriteLine($"{address.Validate().Count} structural issues");

// Text that does not say which country it is in is refused; give the country.
Console.WriteLine(PostalAddress.TryParse("Unter den Linden 77, 10117 Berlin", out _) ? "parsed" : "the country cannot be told: give one");
Console.WriteLine(PostalAddress.Parse("Unter den Linden 77, 10117 Berlin", Region.Parse("DE")).Country.Code);

// Names and companies.
PersonName person = PersonName.Parse("DR. MARÍA JOSÉ GARCÍA LÓPEZ", Region.Parse("ES"));
Console.WriteLine($"{person.Prefix.Text} | {person.Given.Text} | {person.Family.Text} | {person.SecondFamily.Text} | key {person.Key}");
CompanyName company = CompanyName.Parse("Muster Aktiengesellschaft", Region.Parse("DE"));
Console.WriteLine($"{company.Canonical} | {company.Base.Text} | {company.LegalForm?.ElfCode}");

// The same key means the same thing, whatever the kind.
Console.WriteLine(Contacts.Normalize("j.smith@example.com").Kind);
Console.WriteLine(Contacts.SameKey("(202) 456-1111", "+1 202-456-1111", Region.US));
```

It prints:

```
+12024561111 | +1 202-456-1111 | (202) 456-1111 | FixedLineOrMobile | valid=True
a national number without a region is refused
J.Smith+crm@googlemail.com | key jsmith@gmail.com | FreeProvider, HasDisplayName
https://www.example.com/ | example.com | key example.com | SchemeAssumed, TrackingParametersRemoved
US | springfield | 22162 | Full
1 MAIN ST APT 4, SPRINGFIELD VA 22162
1 Main St Apt 4, Springfield, VA 22162
0 structural issues
the country cannot be told: give one
DE
Dr. | María | García | López | key maria j garcialopez
Muster AG | Muster | 6QQB
Email
True
```

The sample also shows the matcher (`PhoneNumber.FindAll`), the geocoder from `.Phones.Geo`, JSON through the source-generated `ContactJsonContext`, and extraction:

```csharp
ExtractResult note = new ContactExtractor().ExtractText("Name: Jo Smoke\nTel: +1 202 555 0145\njo@example.com");
foreach (ContactRecord r in note.Records)
{
    Console.WriteLine($"{r.Kind}: {r.Name?.Text} | {r.Phones[0].Text} | {r.Emails[0].Text}");
}
// Person: Jo Smoke | +1 202 555 0145 | jo@example.com
```

For pages, `ContactExtractor.Extract(html)` returns the records and `ExtractHtml` returns every field with its source, confidence and byte offsets into the original HTML. Pages of one site merge with `ExtractSite`. Disagreeing values (a stale phone in markup, a different one in the text) are kept, each with its source. Extraction runs on what you give it and stores nothing; responsibility for lawful processing of the personal data it finds sits with the caller (see [docs/extraction.md](docs/extraction.md)).

Low-level forms take spans and return `OperationStatus` plus a `ParseDetail`; phones, names and emails also have batch forms (`PhoneNumberParser.ParseMany`, `NameParsing.SplitMany`, `EmailParser.ParseMany`), and addresses are parsed one at a time. The low-level address form keeps a partial reading when the country cannot be told (`AddressFacts.CountryUndetermined`), where `PostalAddress.Parse` refuses. Explicit metadata (`PhoneMetadata.LoadXml`; numbers parsed with it answer from it) can be supplied instead of the built-in tables.

## Coming from another library

[docs/migrating.md](docs/migrating.md) maps libphonenumber (Java and C#), libpostal (`parse_address`, `expand_address`) and python-nameparser / probablepeople calls to OneContact. It is a table of what to call, not a compatibility layer.

## Offline, NativeAOT and trimming

- Core references the .NET base class library only. No native code, no P/Invoke, no reflection-based serialization, no `Reflection.Emit`.
- Metadata, structural tables, authority rules, dictionaries and legal-form tables are compiled into the assembly as data and read on first use.
- `IsAotCompatible` and `IsTrimmable` are on, with warnings as errors. [samples/OneContact.AotSmoke](samples/OneContact.AotSmoke/Program.cs) is published with NativeAOT and exercises the library.
- JSON uses `Utf8JsonReader`/`Utf8JsonWriter` and a source-generated context (`ContactJsonContext`).

## Results

The library is measured against the leaders it replaces. Every number below was measured; the evaluation sets behind real-text rows are private and only aggregates are published.

### Exact agreement

| Part | Scope | Metric | OneContact | Reference | Verdict |
|---|---|---|---|---|---|
| Phones: parse, validate, type, every format, region, possibility, examples | every region and non-geographic code | mismatches on generated cases | 0 of 2,819,630 results (141,206 cases, 2 seeds) | libphonenumber 9.0.43 | exact |
| Phones: as-you-type, matcher (every leniency), short numbers | every region | mismatches on generated cases | 0 of 969,881 results (207,679 cases, 2 seeds) | libphonenumber 9.0.43 | exact |
| Phone geocoder, carrier and time zones (`Phones.Geo`) | every calling code | mismatches on generated cases | 0 of 1,159,521 cases (2 seeds) | libphonenumber geocoder 3.43, carrier 2.43 | exact |
| URL | WPT `urltestdata.json` | entries passing | 896 / 896 | WHATWG URL Standard conformance data | exact |
| URL | WPT `setters_tests.json`, `toascii.json` | entries passing | 278 / 278, 87 / 87 | same | exact |
| Internationalized domain names | `IdnaTestV2.json` | entries passing | 2676 / 2676 | UTS #46 conformance data | exact |
| Public Suffix List | `test_psl.txt` | tests passing | 78 / 78 | the list's own test file | exact |
| Email | our RFC 5322 / 6531 corpus | cases passing | 205 / 205 | the RFCs' examples | exact |
| Email | public isemail test list | cases passing | 164 / 164, with 35 documented expectation overrides | the list's expectations | exact |
| Address standardization, United States and Canada | the authorities' published examples | examples reproduced | 206 / 206 | USPS Publication 28, Canada Post (EN, FR) | exact |
| Address standardization, Tier 2 countries | the posts' and UPU's published examples, five example sets | examples reproduced | 316 / 316 (five example sets of 57, 54, 51, 65 and 89) | national postal authorities, UPU addressing sheets | exact |
| Structural address layer | every libaddressinput region, generated cases | mismatches | 0 of 32,883, with 4 documented intended differences | libaddressinput (released build) | exact, with the 4 differences |

Fuzzing: every parser and loader the packages ship (20 targets: phone strings, the matcher, as-you-type, phone and short-number metadata, email, web addresses, IDNA, addresses, names, companies, `Contacts.Normalize`, HTML and text extraction, the model-file loader of the model packages, JSON converters and the compiled-table reader) was fuzzed for 600 seconds each with AFL++ and SharpFuzz. One bug turned up (a negative span length in the address reader) and is fixed with a regression test; the rerun of that target found none. See [fuzz/README.md](fuzz/README.md).

The four intended differences of the structural layer: (1) we ship a newer data snapshot than the reference build's built-in table; (2) a country with no separate Latin layout uses its main layout, where the reference uses a default one; (3) any language tag with a `Latn` script subtag selects the Latin layout; (4) the convenience `Create` lowercases tags and maps `_` to `-`.

### Honest refusal

The rules never read a text in the wrong country and never print a value the text does not contain; what they cannot read they refuse with a reason. Measured on 4,623 items of real pages (the United States, Canada, every Tier 2 country), with and without the country given: with it, 0 readings in a wrong country; without it, 1 of 3,098 readings with a country was in a wrong country (a Czech-labelled item whose text is Slovak) and 925 more were returned without a country rather than guessed; one standardized state abbreviation (`D.F.` written `CDMX`) was the only printed word not found in its input. Every cause is listed in [docs/maintainers/refusal-rows.md](docs/maintainers/refusal-rows.md).

### Speed

Median time, ours divided by the comparator's (below 1 is faster), measured with BenchmarkDotNet on an x64 machine (AMD Ryzen 9 7950X3D) and an arm64 machine (Apple M2), each alone on the machine. Times, allocations and peak memory per row: [docs/maintainers/speed-gate.md](docs/maintainers/speed-gate.md).

| Operation | Comparator | x64 | arm64 | Verdict |
|---|---|---|---|---|
| Phone parse | libphonenumber-csharp 9.0.42 | 0.71 | 0.75 | faster |
| Phone parse and validate | same | 0.27 | 0.31 | faster |
| Phone format | same | 0.23 | 0.23 | faster |
| Phone number type | same | < 0.01 | < 0.01 | faster |
| As-you-type formatter | same | 0.51 | 0.49 | faster |
| Find numbers in text (Possible / Valid / StrictGrouping / ExactGrouping) | same | 0.87 / 0.53 / 0.54 / 0.53 | 0.97 / 0.60 / 0.60 / 0.59 | faster |
| Short numbers (validity and cost / emergency) | same | 0.34 / 0.67 | 0.26 / 0.66 | faster |
| Geocoder / carrier / time zones | same | 0.80 / 0.53 / 0.59 | 0.83 / 0.53 / 0.59 | faster |
| Email parse (mixed / ASCII / IDN) | MimeKit 4.18.2 `MailboxAddress` | 0.84 / 0.86 / 0.82 | 0.81 / 0.80 / 0.94 | faster |
| Email parse (mixed / ASCII / IDN) | `System.Net.Mail.MailAddress` | 1.98 / 1.85 / 2.82 | 1.50 / 1.43 / 2.45 | slower; more accurate (agrees with the RFC verdict on 32 of 33 cases, against 30) |
| URL parse | AngleSharp 1.9.1 `Url` | 1.01 | 0.94 | at par; more accurate (WPT 896 / 896, against 503 / 896) |
| Public suffix lookup | Nager.PublicSuffix 3.8.0 | 0.24 | 0.29 | faster |
| Person name parse | NameParserSharp 1.5.0 | 0.70 | 0.73 | faster |
| US address parse, country given | AddressParser 1.0.3 (US-only regex parser) | 0.10 | 0.10 | faster and more accurate |
| Extraction from text | Microsoft.Recognizers.Text 1.8.13 sequence finding | 0.51 | 0.34 | faster |
| Extraction from HTML | same | 0.77 | 0.50 | faster |

**Name parsing with a model package is slower than NameParserSharp**, about 6 to 8 times its time (rules only: 0.70, in the table above). Each name the rules leave open runs the model's encoder, about 0.14 ms per call, and about a third of ordinary names reach it. What it buys: person, company and several-people classification and legal-form detection, which NameParserSharp does not do, with person-token accuracy at or above NameParserSharp's on our evaluation sets. Reading running text with a model package is likewise slower than Microsoft.Recognizers.Text, which finds no names, organizations or addresses.

With a model package referenced (the same inputs; ours divided by the comparator's, x64 / arm64):

| Operation | Comparator | Tier1 | `.Models` | Verdict |
|---|---|---|---|---|
| Person name parse (38 curated names) | NameParserSharp 1.5.0 | 0.74 / 0.74 | 0.74 / 0.75 | faster on these names; on ordinary names 6 to 8 times its time, as above |
| US address parse, country given | AddressParser 1.0.3 | 1.20 / 1.77 | 1.19 / 1.77 | slower: the model reads the 8.5 % of the test addresses whose recipient lines the rules leave open (about 0.2 ms each) |
| Extraction from HTML | Microsoft.Recognizers.Text 1.8.13 | 0.79 / 0.50 | 0.85 / 0.50 | faster (rules-only is 0.79 / 0.49) |
| Extraction from text | same | 0.53 / 0.34 | 0.55 / 0.34 | faster (rules-only is 0.52 / 0.33); with `.Models.Accurate` also referenced 0.53 / 0.33 |

Extraction with a model package is no slower than rules-only by more than a few percent: it no longer runs the span model on text, and on web pages the name head only fills names the rules leave open. Loading a model and the first calls in a fresh process: Tier1 about 80 ms and 200 ms, `.Models` about 90 ms and 200 ms, Accurate about 770 ms and 260 ms; peak resident set 130, 140 and 760 MB on x64 (110, 125 and 730 MB on arm64). Method and the load of the machines: [docs/maintainers/speed-gate.md](docs/maintainers/speed-gate.md).

The US-only comparator assumes a US address, so the address row gives OneContact the country too; without it, OneContact first works out which country the text is in (0.96 on x64, 1.05 on arm64). First call in a fresh process: 13 to 75 ms per kind, 359 ms for HTML extraction (x64).

### Size

| Package | Size | libpostal |
|---|---|---|
| `RecursiveAI.OneContact` | 1.39 MB | about 2 GB of data |
| `RecursiveAI.OneContact.Phones.Geo` | 1.52 MB | |
| `RecursiveAI.OneContact.Extraction` | 0.21 MB | |
| `RecursiveAI.OneContact.Models.Tier1` | 9.43 MB | |
| `RecursiveAI.OneContact.Models` | 21.2 MB | |
| `RecursiveAI.OneContact.Models.Accurate` | 9.27 MB, plus the 136 MB encoder package | |

### Trained models

What the model packages (`RecursiveAI.OneContact.Models.Tier1`, `.Models`, `.Models.Accurate`) add to the rules, measured on frozen pages of real websites (Common Crawl, each item checked and labelled by a reviewer; the sets are private, only aggregates are published). The rules read first and the model only decides what they leave open. The tables show the `.Models` package; the others, the sets and the 95% intervals (a paired bootstrap, 1000 resamples) are in [docs/maintainers/trained-rows-1.1.md](docs/maintainers/trained-rows-1.1.md) and its `.tsv`.

**Address parsing**, field F1 on the coarse labels, against the better of libpostal 1.1.4 and Senzing's model 1.2.0 (the reference runs with and without the country's name added to its input). Where the interval of the difference includes zero the row is within noise; the sets are small, so read the item counts.

| Country | Items | Ours, country given | Best of libpostal 1.1.4 and Senzing 1.2.0 | Difference [95% CI] | Ours, no country | Difference [95% CI] |
|---|---|---|---|---|---|---|
| AD | 46 | 78.9 | 83.0 | -4.1 [-10.5, +1.6] | 79.9 | -2.4 [-7.8, +2.8] |
| AT | 142 | 91.3 | 91.4 | -0.0 [-2.6, +2.4] | 91.0 | -0.4 [-3.2, +2.4] |
| AU | 123 | 96.0 | 94.9 | +1.1 [-1.4, +3.3] | 94.5 | -0.4 [-3.7, +2.4] |
| BE | 112 | 93.5 | 92.9 | +0.7 [-2.2, +3.6] | 92.2 | -0.7 [-3.5, +2.3] |
| CA | 244 | 94.9 | 93.8 | +1.2 [-0.5, +2.8] | 94.9 | +1.4 [-0.3, +3.1] |
| CH | 122 | 94.5 | 91.8 | +2.6 [+0.1, +5.1] | 93.7 | +2.7 [-0.4, +5.7] |
| CZ | 131 | 96.7 | 93.2 | +3.5 [+1.6, +5.7] | 96.4 | +3.1 [+1.3, +5.4] |
| DE | 123 | 92.0 | 88.0 | +4.0 [+1.1, +7.2] | 91.3 | +3.2 [+0.2, +6.5] |
| DK | 138 | 96.7 | 91.5 | +5.2 [+2.3, +8.2] | 96.6 | +6.3 [+3.5, +9.1] |
| EE | 170 | 92.3 | 86.9 | +5.3 [+2.7, +8.3] | 91.7 | +5.1 [+2.4, +8.2] |
| ES | 132 | 88.1 | 82.8 | +5.3 [+1.7, +9.1] | 82.2 | -0.6 [-3.9, +3.0] |
| FI | 103 | 96.3 | 88.8 | +7.4 [+3.8, +11.3] | 94.6 | +7.5 [+3.9, +11.8] |
| FR | 101 | 86.2 | 80.9 | +5.3 [+0.7, +9.7] | 85.6 | +4.7 [-0.1, +9.3] |
| GB | 138 | 85.9 | 87.0 | -1.1 [-4.3, +2.3] | 85.9 | -1.1 [-4.3, +2.3] |
| HR | 133 | 95.4 | 93.8 | +1.6 [-0.6, +3.6] | 95.3 | +1.5 [-0.6, +3.5] |
| HU | 103 | 92.4 | 91.4 | +1.0 [-2.2, +4.3] | 91.6 | +0.2 [-3.4, +3.8] |
| IE | 117 | 78.7 | 65.4 | +13.3 [+8.5, +18.3] | 76.2 | +10.8 [+5.3, +16.2] |
| IM | 25 | 87.5 | 91.9 | -4.4 [-10.9, +0.9] | 85.3 | -6.6 [-14.0, +0.0] |
| IS | 40 | 91.3 | 92.4 | -1.1 [-6.8, +5.1] | 91.3 | -0.8 [-6.8, +5.8] |
| IT | 60 | 96.0 | 89.3 | +6.7 [+3.3, +10.4] | 92.9 | +3.5 [-1.1, +7.8] |
| LI | 117 | 95.1 | 92.4 | +2.6 [-0.2, +5.7] | 95.1 | +2.6 [-0.2, +5.7] |
| LT | 19 | 91.6 | 89.8 | +1.8 [-2.6, +7.1] | 86.8 | -1.8 [-11.5, +7.9] |
| LU | 92 | 91.2 | 85.2 | +6.0 [+1.7, +10.4] | 92.0 | +6.8 [+2.5, +10.9] |
| LV | 66 | 93.6 | 89.7 | +3.9 [+0.3, +8.0] | 93.6 | +3.9 [+0.3, +8.0] |
| MC | 38 | 87.3 | 78.1 | +9.2 [+1.7, +17.3] | 87.3 | +9.2 [+1.7, +17.3] |
| MT | 49 | 75.1 | 42.7 | +32.3 [+22.2, +43.4] | 78.5 | +37.5 [+27.9, +48.6] |
| MX | 144 | 78.1 | 66.3 | +11.8 [+7.1, +16.4] | 77.2 | +10.9 [+6.3, +15.7] |
| NL | 117 | 97.6 | 58.2 | +39.4 [+34.9, +43.6] | 97.6 | +41.5 [+37.1, +46.0] |
| NO | 85 | 93.4 | 94.8 | -1.4 [-4.3, +1.7] | 92.2 | -1.2 [-4.7, +2.6] |
| PL | 128 | 97.9 | 95.5 | +2.4 [+0.5, +4.4] | 97.9 | +2.4 [+0.5, +4.4] |
| PT | 55 | 79.2 | 73.8 | +5.4 [-1.1, +11.5] | 79.2 | +5.4 [-1.1, +11.5] |
| RO | 141 | 73.3 | 68.2 | +5.1 [+0.5, +9.7] | 73.0 | +5.5 [+0.6, +10.2] |
| SE | 49 | 97.1 | 96.1 | +1.0 [-2.2, +5.1] | 95.6 | -0.1 [-4.0, +4.5] |
| SI | 114 | 96.6 | 95.7 | +0.9 [-0.7, +2.6] | 97.0 | +2.2 [+0.3, +4.5] |
| SK | 134 | 95.6 | 94.2 | +1.4 [+0.1, +3.0] | 95.4 | +1.8 [-0.2, +4.2] |
| SM | 61 | 85.7 | 75.6 | +10.1 [+2.9, +16.5] | 86.1 | +10.6 [+3.8, +16.8] |
| US | 250 | 98.2 | 98.4 | -0.2 [-1.2, +0.8] | 98.2 | -0.2 [-1.2, +0.8] |

**Names**, accuracy per word for person and company names, classification (person, company, several people) and legal-form detection, against python-nameparser 2.8.2, probablepeople 0.5.6 and cleanco 2.3 (the best of them in brackets). Where no reference reaches 80 the row is held to our own first score, its floor (shown as `floor`).

| Country | Person tokens | Company tokens | Class | Legal form |
|---|---|---|---|---|
| AD |  | 97.1 (floor 97.14) | 100.0 (probablepeopl 88.9) | 100.0 (floor 100.00) |
| AT | 95.1 (nameparser 95.1) | 54.9 (probablepeopl 63.4) | 79.4 (floor 79.41) | 96.8 (cleanco 96.8) |
| AU | 100.0 (nameparser 100.0) | 83.3 (floor 83.33) | 86.3 (floor 86.27) | 100.0 (floor 100.00) |
| BE | 89.0 (nameparser 89.0) | 51.3 (probablepeopl 61.8) | 73.4 (probablepeopl 75.0) | 100.0 (floor 100.00) |
| CA | 95.2 (nameparser 98.1) | 87.0 (probablepeopl 87.2) | 93.2 (probablepeopl 94.8) | 99.2 (cleanco 96.7) |
| CH | 95.6 (nameparser 100.0) | 68.2 (probablepeopl 71.6) | 80.0 (floor 80.00) | 94.3 (cleanco 97.1) |
| CZ | 100.0 (nameparser 97.0) | 90.7 (floor 90.74) | 97.7 (floor 97.70) | 100.0 (floor 100.00) |
| DE | 95.2 (nameparser 95.2) | 61.4 (probablepeopl 64.3) | 78.8 (probablepeopl 80.3) | 96.8 (cleanco 93.5) |
| DK | 93.6 (nameparser 93.6) | 72.7 (floor 72.73) | 89.1 (probablepeopl 81.8) | 95.8 (cleanco 95.8) |
| EE | 96.2 (nameparser 100.0) | 98.2 (floor 98.15) | 97.8 (probablepeopl 84.8) | 100.0 (cleanco 95.0) |
| ES | 100.0 (nameparser 89.2) | 99.4 (floor 99.40) | 100.0 (probablepeopl 82.1) | 100.0 (cleanco 92.9) |
| FI | 89.6 (nameparser 89.6) | 87.0 (floor 87.04) | 96.3 (floor 96.30) | 88.9 (cleanco 83.3) |
| FR | 95.6 (nameparser 97.1) | 62.7 (floor 62.71) | 79.3 (floor 79.31) | 92.6 (cleanco 88.9) |
| GB | 91.6 (nameparser 96.8) | 96.8 (probablepeopl 81.4) | 98.9 (probablepeopl 93.4) | 100.0 (cleanco 90.7) |
| GG | 100.0 (nameparser 100.0) | 100.0 (probablepeopl 91.1) | 100.0 (probablepeopl 92.5) | 100.0 (cleanco 81.5) |
| HR | 97.7 (nameparser 97.7) | 80.0 (floor 80.00) | 87.5 (floor 87.50) | 96.8 (cleanco 96.8) |
| HU | 96.1 (floor 96.08) | 94.8 (floor 94.81) | 100.0 (probablepeopl 81.8) | 83.3 (cleanco 83.3) |
| IE | 91.7 (nameparser 97.9) | 100.0 (probablepeopl 90.1) | 98.8 (probablepeopl 91.2) | 100.0 (cleanco 93.0) |
| IM | 100.0 (nameparser 98.8) | 100.0 (probablepeopl 92.6) | 100.0 (probablepeopl 91.9) | 100.0 (cleanco 85.7) |
| IS |  | 96.2 (floor 96.15) | 100.0 (floor 100.00) | 100.0 (cleanco 100.0) |
| IT | 97.2 (nameparser 98.3) | 99.3 (floor 99.26) | 100.0 (floor 100.00) | 100.0 (cleanco 95.0) |
| JE | 100.0 (nameparser 100.0) | 99.0 (probablepeopl 83.3) | 100.0 (probablepeopl 94.7) | 100.0 (cleanco 93.5) |
| LI | 92.7 (nameparser 93.9) | 67.6 (floor 67.61) | 76.3 (floor 76.27) | 96.7 (cleanco 86.7) |
| LT | 91.3 (nameparser 95.7) | 90.9 (floor 90.91) | 100.0 (probablepeopl 80.0) | 84.6 (floor 84.62) |
| LU | 97.1 (nameparser 91.3) | 54.6 (probablepeopl 59.8) | 65.7 (probablepeopl 73.1) | 100.0 (cleanco 81.6) |
| LV | 100.0 (nameparser 100.0) | 100.0 (floor 100.00) | 100.0 (floor 100.00) | 100.0 (cleanco 90.0) |
| MC |  | 28.8 (floor 28.81) | 30.6 (probablepeopl 36.1) | 100.0 (cleanco 100.0) |
| MT | 95.7 (nameparser 97.4) | 100.0 (probablepeopl 89.7) | 100.0 (probablepeopl 89.3) | 100.0 (cleanco 96.7) |
| MX | 93.5 (nameparser 88.7) | 91.3 (floor 91.26) | 86.3 (floor 86.27) | 100.0 (floor 100.00) |
| NL | 97.9 (nameparser 97.9) | 39.8 (probablepeopl 45.5) | 64.6 (probablepeopl 67.1) | 95.2 (cleanco 95.2) |
| NO | 95.0 (nameparser 95.0) | 82.7 (floor 82.69) | 94.1 (floor 94.12) | 100.0 (cleanco 100.0) |
| PL | 100.0 (nameparser 89.4) | 59.8 (floor 59.84) | 71.0 (floor 70.97) | 86.1 (floor 86.11) |
| PT | 98.0 (nameparser 94.1) | 100.0 (floor 100.00) | 100.0 (probablepeopl 81.5) | 100.0 (cleanco 100.0) |
| RO | 80.4 (nameparser 80.4) | 87.5 (floor 87.50) | 97.9 (floor 97.87) | 85.2 (cleanco 85.2) |
| SE | 100.0 (nameparser 100.0) | 87.2 (floor 87.23) | 100.0 (probablepeopl 83.9) | 83.3 (cleanco 83.3) |
| SI | 93.2 (nameparser 97.7) | 85.7 (floor 85.71) | 91.7 (floor 91.67) | 96.7 (floor 96.67) |
| SK | 96.3 (nameparser 98.2) | 98.6 (floor 98.59) | 100.0 (floor 100.00) | 100.0 (cleanco 100.0) |
| SM | 100.0 (nameparser 96.5) | 99.1 (floor 99.09) | 100.0 (probablepeopl 89.2) | 100.0 (cleanco 100.0) |
| US | 99.0 (nameparser 99.7) | 89.2 (floor 89.18) | 94.5 (probablepeopl 95.2) | 93.8 (cleanco 98.2) |
| VA | 90.0 (nameparser 90.0) |  | 100.0 (probablepeopl 81.0) |  |

**Extraction from web pages**, value F1 of the contacts found in a page's visible text, on 113 frozen pages (CC-MAIN-2026-47, US and Canada), against the best reference for each field type (libphonenumber 9.0.43 `findNumbers`, Microsoft.Recognizers.Text 1.8.13, spaCy 3.8.18 `en_core_web_trf` for people and organizations). "Rules" is the library without a model package, "`.Models`" with it. Every row is above or within noise; none loses.

| Field | Gold | Rules | `.Models` | Best reference | Rules, difference [95% CI] | `.Models`, difference [95% CI] |
|---|---|---|---|---|---|---|
| Phone | 85 | 98.2 | 98.2 | libphonenumber 97.7 | +0.60 [-1.75, +3.54] | +0.60 [-1.75, +3.54] |
| Email | 50 | 100.0 | 100.0 | recognizers 93.6 | +6.38 [+2.04, +12.50] | +6.38 [+2.04, +12.50] |
| Website | 16 | 50.8 | 50.8 | recognizers 50.8 | +0.00 [-3.40, +3.12] | +0.00 [-3.40, +3.12] |
| Person | 39 | 57.7 | 56.6 | spacy 14.1 | +43.64 [+28.05, +57.39] | +42.55 [+26.91, +56.44] |
| Organization | 87 | 72.1 | 70.7 | spacy 14.6 | +57.50 [+49.79, +65.43] | +56.08 [+48.26, +64.33] |

Addresses (80.0) and grouped records (72.5, with and without `.Models`) have no reference system. A model package only fills names the rules leave open and never changes a rules reading, so no row is below the rules beyond noise (person -1.1 [-2.4, 0.0], organization -1.4 [-3.8, 0.0], paired).

**Extraction from text** (CRM notes and user-generated text), the same measure on 139 frozen items (US and Canada). Every row is above or within noise of its best reference; none loses.

| Field | Gold | Rules | `.Models` | Best reference | Rules, difference [95% CI] | `.Models`, difference [95% CI] |
|---|---|---|---|---|---|---|
| Phone | 50 | 100.0 | 100.0 | libphonenumber 99.0 | +1.01 [+0.00, +3.64] | +1.01 [+0.00, +3.64] |
| Email | 31 | 93.9 | 93.9 | recognizers 95.4 | -1.45 [-4.89, +0.00] | -1.45 [-4.89, +0.00] |
| Website | 13 | 65.0 | 65.0 | recognizers 58.5 | +6.46 [+0.00, +16.14] | +6.46 [+0.00, +16.14] |
| Person | 17 | 53.3 | 54.5 | spacy 47.1 | +6.27 [-12.68, +21.54] | +7.49 [-12.59, +23.28] |
| Organization | 40 | 64.9 | 64.1 | spacy 27.4 | +37.51 [+20.12, +52.38] | +36.67 [+19.69, +51.20] |

People are the weak row: 17 gold persons, so every interval is wide. With a model package referenced the extractor reads the same fields as without it (the span model never adds a field), so addresses (63.4) and records (71.3) are the same as the rules'; only the name head can move a row, and none is below the rules beyond noise.

Not in these tables, and listed with their numbers in the maintainers document: Jersey and Guernsey addresses (too few pages); and speed with a model package, below.

How the rows are measured is described in [docs/index.md](docs/index.md) under evaluation.

## Building

```
dotnet build OneContact.Release.slnx -c Release
dotnet test --solution OneContact.Release.slnx -c Release
```

`OneContact.Release.slnx` holds the six packages, their tests and samples, and restores from nuget.org; `OneContact.slnx` adds the training recipes, tools, benchmarks and the model samples. The model packages embed trained weights, which are not in git: they are the assets of a GitHub release, and `tools/weights/fetch.sh` downloads them and checks each against the manifest in its package ([docs/models.md](docs/models.md)). Without them the model projects still build and their tests skip. Build output goes outside the source tree: set `ONECONTACT_ARTIFACTS` to a directory, or leave it unset to use `artifacts/`. How the code and its data fit together: [docs/architecture.md](docs/architecture.md). Where the tools keep data, models and evaluation sets: [docs/tools-environment.md](docs/tools-environment.md). All documentation: [docs/index.md](docs/index.md).

Licensed `MIT OR Apache-2.0`. Copyright (c) Recursive AI, LLC. Third-party data is listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Home: <https://recursiveai.org/onecontact/>
