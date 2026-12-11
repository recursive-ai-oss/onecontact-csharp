# Packages, models and deployment

## Packages

All packages share one version.

| Package | Depends on | Contents |
|---|---|---|
| `RecursiveAI.OneContact` | the .NET base class library only | The value types, `Contacts`, keys and flags, JSON converters; phones, email, web addresses, addresses (structural layer for every country; full rules for the United States, Canada, Mexico, Australia, the United Kingdom and Crown dependencies, and the Latin-script countries of Europe), names and companies |
| `RecursiveAI.OneContact.Phones.Geo` | core | Geocoder, carrier and time-zone mappers for phone numbers |
| `RecursiveAI.OneContact.Extraction` | core, OneHtml | `ContactExtractor`: markup readers, visible-text reading, obfuscation decoding, records, site merge |
| `RecursiveAI.OneContact.Models.Tier1` | core, OneNLP, OneModel | Trained models for the United States and Canada: an address-field head, a name head and a contact-span head on one small shared encoder (about 10 MB) |
| `RecursiveAI.OneContact.Models` | core, OneNLP, OneModel | The same heads for the United States, Canada, Mexico, Australia, the United Kingdom and the Latin-script countries of Europe (about 23 MB) |

The rules read what is certain (phone metadata, postcode patterns, region names, authority abbreviations, legal forms, titles, line structure) and say so in `ParseDetail`. They never read a text in the wrong country and never print a value the text does not contain. Text they cannot read is refused with a reason: when only a trained model could fill a field, the reason names the package that does so; when the country cannot be told, `address.country-undetermined` asks you to give one.

## Model packages

```
dotnet add package RecursiveAI.OneContact.Models
```

Reference one model package next to `RecursiveAI.OneContact` and nothing else changes in your code: the package registers itself, the parsers ask it only for what the rules leave open, and a model never overrules a rule hit. `ParseDetail` says for each field whether a rule or the model decided it. The weights are embedded in the package's assembly, so there is no download and no file to ship, and the package works in NativeAOT and trimmed applications. Models run on OneNLP and OneModel in managed code.

- `RecursiveAI.OneContact.Models.Tier1` covers the United States and Canada. `RecursiveAI.OneContact.Models` covers those and the other countries with full address support; when both are referenced the larger one is used.
- Extraction reads only rules and markup (a span model never adds fields); a model package serves address and name normalization.
- A preview package, `RecursiveAI.OneContact.Models.Accurate`, is built in this repository but not published: it puts the same heads over a larger multilingual encoder, and on the measured sets it does not improve on the fast-tier packages (see [docs/models-accurate.md](models-accurate.md)).
- Without a model package, text only a model could read is refused with `address.model-required`, which names the package to add.
- The registers, name lists and other data the weights were trained on, with their licences, are in each package's `PROVENANCE.md` and `THIRD-PARTY-NOTICES.md`. `RecursiveAI.OneContact.Models` was trained in part on OpenStreetMap addresses: © OpenStreetMap contributors, ODbL 1.0.

Details: [docs/models.md](models.md), [docs/models-superset.md](models-superset.md).

## More of the API

The [quick-start sample](../samples/OneContact.QuickStart/Program.cs) also shows the matcher (`PhoneNumber.FindAll`), the geocoder from `.Phones.Geo`, JSON through the source-generated `ContactJsonContext`, and extraction.

For pages, `ContactExtractor.Extract(html)` returns the records and `ExtractHtml` returns every field with its source, confidence and byte offsets into the original HTML. Pages of one site merge with `ExtractSite`. Disagreeing values (a stale phone in markup, a different one in the text) are kept, each with its source. Extraction runs on what you give it and stores nothing; responsibility for lawful processing of the personal data it finds sits with the caller (see [docs/extraction.md](extraction.md)).

Low-level forms take spans and return `OperationStatus` plus a `ParseDetail`; phones, names and emails also have batch forms (`PhoneNumberParser.ParseMany`, `NameParsing.SplitMany`, `EmailParser.ParseMany`), and addresses are parsed one at a time. The low-level address form keeps a partial reading when the country cannot be told (`AddressFacts.CountryUndetermined`), where `PostalAddress.Parse` refuses. Explicit metadata (`PhoneMetadata.LoadXml`; numbers parsed with it answer from it) can be supplied instead of the built-in tables.

## Offline, NativeAOT and trimming

- Core references the .NET base class library only. No native code, no P/Invoke, no reflection-based serialization, no `Reflection.Emit`.
- Metadata, structural tables, authority rules, dictionaries and legal-form tables are compiled into the assembly as data and read on first use.
- `IsAotCompatible` and `IsTrimmable` are on, with warnings as errors. [samples/OneContact.AotSmoke](../samples/OneContact.AotSmoke/Program.cs) is published with NativeAOT and exercises the library.
- JSON uses `Utf8JsonReader`/`Utf8JsonWriter` and a source-generated context (`ContactJsonContext`).
