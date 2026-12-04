# Changelog

All notable changes are recorded here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [1.1.2] - 2026-12-04

### Fixed

- With the `.Models` package, a postcode that the model read (when the rules could not read the street) kept the spacing it was written with: `1013RG Amsterdam` gave the postal code `1013RG` instead of the Dutch `1013 RG`, and a British `B113LZ` stayed unspaced. A model-read postcode is now written as its authority writes it, as the rules do (`1013 RG`, `B11 3LZ`, `1000-001`, `00-001`, `LV-1050`), with a country given and without. The model's span still points at the postcode as written. Postcodes read by the rules are unchanged. Because the key is built from the standardized postcode, the key of such an address changes with it (to the key the same address already had when the rules read it).
- The 1.1.1 note on postcode forms that settle the country is corrected: it applies to an address with a street line. A postcode and town with no street (`1013RG Amsterdam`) have no delivery line, so the rules refuse them with a country given and without; with a model package the fields are read from its labels.

## [1.1.1] - 2026-12-04

### Fixed

- With a model package referenced, an address with no country given could come back as a United States address when it was from somewhere else: with the `.Models` package, a British postcode such as `B11 3LZ` passed a check meant to accept only Canadian postal codes, so the model's American reading was returned; the Tier 1 package had no such check and read any text it was given as American. A missing country now means the country is inferred from the text, never defaulted to the United States.
- In an address that has a street line, a postcode written in a form only one country uses now settles the country by itself (a postcode and town alone have no delivery line and are refused, as with a country given): British (with Jersey, Guernsey and the Isle of Man by their postcode areas), Irish Eircode, Dutch, Portuguese, Polish, Latvian `LV-`, Lithuanian `LT-`, Luxembourg `L-`, Maltese and Andorran. The text is read as that country by the rules or, where they cannot read the street, from the model's labels (`ParseDetail` says which decided each field). A country written in the text that disagrees with the postcode form is not overridden by it.
- A reading by the United States or Canada model now stands without a country given only when the text shows it is American or Canadian: the country written out, a state or province in capitals, a ZIP+4 or a Canadian postal code. Otherwise the fields come back with no country (`PostalAddress.Parse` throws `address.country-undetermined`, as for any text whose country cannot be told). Shared forms (four or five digits alone) stay undetermined unless other evidence in the text decides. With the Tier 1 package, street-only lines without American or Canadian evidence now come back undetermined instead of American. Reads with a country given, and American and Canadian text with a state, province or postal code, are unchanged.
- The same check applies to the rules alone: a country code after a postcode-first town (`74821 Beispielstadt, DE`, `1013RG Amsterdam, NL`, `92101 Piešťany, SK`) is not read as Delaware, Newfoundland or Saskatchewan.
- Documentation: the `address.model-required` description names only the published model packages; the architecture and names notes and the `.Models` package links are as of 1.1.

## [1.1.0] - 2026-12-02

### Added

- The trained model packages `RecursiveAI.OneContact.Models.Tier1` and `RecursiveAI.OneContact.Models`, each with its weights embedded in the assembly (no download, NativeAOT and trim clean):
  - `RecursiveAI.OneContact.Models.Tier1`: address-field, name and contact-span heads for the United States and Canada on one small shared encoder (about 10 MB).
  - `RecursiveAI.OneContact.Models`: the same heads for the United States, Canada, Mexico, Australia, the United Kingdom and the Latin-script countries of Europe (about 23 MB). Trained on open national address registers and OpenStreetMap addresses (© OpenStreetMap contributors, ODbL 1.0, credited in the package notices), national name lists and company registers.
  A referenced model package registers itself; the parsers ask it only for what the rules leave open and it never overrules a rule hit, and `ParseDetail` says which one decided each field. Without one, text only a model could read is refused with `address.model-required`, which names the package to add.
- Package icon on every package.
- `tools/weights/`: stage, fetch and check the two weight files against the manifests in the packages. The continuous-integration and release workflows download them from a GitHub release of the repository, and the release workflow runs the model tests and packs five packages.

### Changed

- The model packages depend on `RecursiveAI.OneNlp.Neural` 1.0.0 and `RecursiveAI.OneModel` 1.3.0. The weight files are unchanged and give byte-identical output under them. The core, `.Phones.Geo` and `.Extraction` packages are unchanged in behaviour.
- `OneContact.Release.slnx` holds all five packages and their tests, and restores from nuget.org alone.
- `RecursiveAI.OneContact.Models`: the name heads are retrained on the package's shared encoder (address and contact-span output unchanged), and Irish person names now use the model's person-or-company reading where the rules have no evidence either way.
- Extraction no longer reads the contact-span head, on plain text either: with a model package referenced, `ContactExtractor` returns the rules' and markup's fields (it was worse than the rules alone on real CRM text). A text name that is or contains a markup record's name takes that record's kind, so the name head cannot turn a markup person into an organization; on a web page the name head only fills names the rules leave open.
- Name parsing with a model package is slower than with the rules alone: each name the rules leave open runs the model's encoder (about 0.14 ms). Rules-only parsing is unchanged.

### Fixed

- Documentation: `Reason` (not `ReasonCode`) is the property that carries the reason of a `ContactParseException`; Irish street lines in the Postal rendering are left as written, as the code does.

## [1.0.0] - 2026-11-07

First release. All packages share one version. `KeyVersion.V1` is frozen with this release: from here on, any change to a key rule ships as a new version.

### Added

**`RecursiveAI.OneContact` (the .NET base class library only)**

- Value types `PhoneNumber`, `EmailAddress`, `WebAddress`, `PostalAddress`, `PersonName` and `CompanyName`, and `Region`. Each has `Parse`/`TryParse` on strings and spans, a canonical form, a versioned comparison key (`KeyVersion`), flags, and offsets into the input. They implement `ISpanParsable<T>`, `ISpanFormattable` and `IEquatable<T>`, and ship System.Text.Json converters and a source-generated `ContactJsonContext`. `ParseDetail`, reason codes (`ReasonCode.Id` and `ReasonCode.Value`) and the `OperationStatus`-returning low level are available for every type; `Contacts.Normalize` and `Contacts.SameKey` work across types.
- Phones for every region in libphonenumber's metadata: parse, validate, possibility, number type, E.164, international, national, RFC 3966, out-of-country and mobile-dialing formats, `AsYouTypeFormatter`, a matcher with leniency levels, short numbers with their cost classes, and example numbers. A `PhoneNumberParser` loads user-supplied newer metadata. Results equal libphonenumber 9.0.43 on generated cases for every region and operation.
- Email: RFC 5322 and RFC 6531 addresses with display names and obsolete forms, IDNA (UTS #46) domains, provider-aware keys (Gmail, Outlook, Yahoo, Fastmail), role, free-provider and disposable flags, and typo suggestions that are never applied.
- Web addresses: the WHATWG URL Standard and the Public Suffix List (shipped unmodified), tracking parameters removed from the canonical form, a missing scheme assumed as `https` and flagged, social-profile flags, `IsWebsite`.
- Addresses: a structural layer for every region in libaddressinput's data (fields, layout, required fields, postcode patterns, `Validate()`); parsing, standardization to each postal authority's published style (`AddressStyle.Postal` and `AddressStyle.Display`, single-line and multi-line), structural validation and libpostal-style expansions for the United States, Canada, Mexico, Australia, the United Kingdom with Jersey, Guernsey and the Isle of Man, and the Latin-script countries of Europe (Austria, Belgium, Croatia, Czechia, Denmark, Estonia, Finland, France, Germany, Hungary, Iceland, Ireland, Italy, Latvia, Liechtenstein, Lithuania, Luxembourg, Malta, Monaco, the Netherlands, Norway, Poland, Portugal, Romania, San Marino, Slovakia, Slovenia, Spain, Sweden, Switzerland, Andorra and the Vatican). Country inference from the text when no country is given; `address.country-undetermined` when the text does not say. `PostalAddressJsonConverter(Region)` reads strings as free text of a country.
- Person names (titles, suffixes, particles, second family names, name order, several people in one string, casing restoration traced to offsets) and company names (ISO 20275 legal forms with ELF codes, DBA and c/o, a leading "The"). Nothing is inferred about gender, origin or salutation.
- Czech, Slovak and Croatian settlement lines between the street and the postcode line are read as the dependent locality, and a Bucharest sector as the dependent locality of the town; an addressee written in front of the street name without a comma (Hungarian and Nordic forms) is not read as part of the street name: the text is refused with `address.model-required`, which names the model package that reads it (from 1.1).
- `ContactModels`, the seam through which a model package registers itself (the packages follow in 1.1); `ParseDetail` says per field whether a rule or a model decided it.

**`RecursiveAI.OneContact.Phones.Geo`**

- `PhoneGeocoder`, carrier and time-zone mappers, with the original-carrier caveat in their documentation.

**`RecursiveAI.OneContact.Extraction`**

- `ContactExtractor` over HTML (string or bytes), plain text, or a set of pages from one site that you supply (it never fetches). Markup readers for JSON-LD, microdata, RDFa Lite, h-card, `mailto:`/`tel:` links and `<address>`; visible-text reading through OneHtml's cascade; decoding of obfuscated emails with a `Deobfuscated` flag; `Person` and `Organization` records with their flat fields, sources, byte offsets into the original HTML, confidence, normalized values and kept disagreements; grouping and key-based de-duplication; site merge; `ContactExtractor.Limits`.

### Notes

- Version 1.0 runs on rules and markup alone: `RecursiveAI.OneContact`, `RecursiveAI.OneContact.Phones.Geo` and `RecursiveAI.OneContact.Extraction`. Text the rules cannot read is refused with a reason, and nothing is read in a wrong country or printed that the text does not contain.
- The trained model packages (`RecursiveAI.OneContact.Models.Tier1`, `RecursiveAI.OneContact.Models` and `RecursiveAI.OneContact.Models.Accurate`) ship in 1.1, after OneNLP 1.0. The `ContactModels` seam in core, which they register through, is part of 1.0.
- Everything runs offline. No package opens a socket, resolves a name or downloads a file.
- `CultureInfo` never affects a result.
- A hinted German, Spanish, Croatian or Mexican address whose postcode also exists in France's overseas range (97xxx, 98xxx) is read in the hinted country. Without a hint, a 97xxx or 98xxx postcode with a German or Mexican cue is not read as French.
- Without a hint, the United States and Canada rules read a text only when it shows the country (a state or province the country has, a ZIP+4, a Canadian postal code, or the country written out). A bare five-digit number after a word, `N.L.` or `B.C.` with a five-digit postcode, and `Baja California` are no longer read as American or Canadian. A Canadian postal code outweighs a five-digit house number, and `6980 LA ROCHE` is not a Dutch postcode.
