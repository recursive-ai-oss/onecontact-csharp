# OneContact

[Website](https://recursiveai.org/onecontact/) · [Docs](https://recursiveai.org/onecontact/docs/) · [Cookbook](https://recursiveai.org/onecontact/cookbook/)

**Phone numbers, email and web addresses, postal addresses and names for
.NET: parse, normalize, match and extract them offline, in pure C#.**
Phones give libphonenumber's exact results, faster; addresses are parsed and
written in the postal authority's style without libpostal's 2 GB of data and
native code. No network, no native code, NativeAOT and trim clean.

[![NuGet](https://img.shields.io/nuget/v/RecursiveAI.OneContact)](https://www.nuget.org/packages/RecursiveAI.OneContact)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)](#install)
[![License](https://img.shields.io/badge/license-MIT%20OR%20Apache--2.0-blue)](#license)

| | OneContact | What you would otherwise use |
|---|---|---|
| Phones | Same answers as libphonenumber on 2.8 million results generated across every region; parse and validate 3.2–3.7× faster, format 4.3× faster | libphonenumber-csharp 9.0 |
| Web addresses | 896 of 896 WHATWG URL tests pass, at the same speed | AngleSharp `Url`: 503 of 896 |
| Postal addresses | 1.4 MB package. With the trained models (21 MB), field accuracy (F1) never measurably below the better of libpostal and Senzing's address model in 37 countries, and up to 39 points above | libpostal: about 2 GB of data and a native library |
| People and organizations in web pages | F1 score (0–100) 57.7 for people and 72.1 for organizations | spaCy `en_core_web_trf`: 14.1 and 14.6 |

Speed measured with BenchmarkDotNet on x64 and arm64. Every row, the
method and the cases where OneContact is slower are in
[the results](docs/results.md).

## Why OneContact

- **One library for every kind of contact value.** Each value comes back
  with a canonical form that keeps what the standard keeps, a comparison
  key that is equal for the same contact written differently (versioned,
  so a stored key never changes meaning), flags (free provider, disposable,
  role account, tracking parameters removed) and offsets back into your
  input.
- **It refuses instead of guessing.** Built-in rules (phone metadata,
  postcode patterns, postal abbreviations, legal forms) read what is
  certain. Free text that doesn't say which country it is in is refused
  with a reason rather than read in the wrong one, and no value is printed
  that the input does not contain. An optional model package reads what
  the rules leave open; `ParseDetail` says which decided each field.
- **Phones for every region**: parse, validate, number type, every format,
  as-you-type formatting, finding numbers in text, short numbers, and (in
  `.Phones.Geo`) geocoder, carrier and time zones.
- **Addresses.** Free-text parsing, standardization to the postal
  authority's style, validation and expansion in 40 countries and territories: the United
  States, Canada, Mexico, Australia, the United Kingdom and Crown
  dependencies, and the Latin-script countries of Europe. For every other
  country, the structure: fields, layout, required fields and postcode
  patterns.
- **Names and companies**: titles, particles, suffixes, name order, several
  people in one string, casing restored; company names with ISO 20275
  legal forms.
- **Extraction** from web pages (JSON-LD, microdata, RDFa, h-card, links,
  visible text) and plain text into person and organization records,
  every field with its source and offsets.

## Install

```sh
dotnet add package RecursiveAI.OneContact
```

The namespace is `RecursiveAI.OneContact`. Target framework `net10.0`.

| Package | Adds |
|---|---|
| `RecursiveAI.OneContact` | Phones, email, web addresses, postal addresses, names and companies. Depends on .NET only. |
| `RecursiveAI.OneContact.Extraction` | `ContactExtractor`: contact records from web pages and text |
| `RecursiveAI.OneContact.Phones.Geo` | Geocoder, carrier and time-zone mappers for phone numbers |
| `RecursiveAI.OneContact.Models` | Optional trained models for the free-text addresses and names the rules leave open (about 21 MB, embedded; no download). `.Models.Tier1` covers only the United States and Canada (about 9 MB). |

Without a model package the rules work alone and refuse what only a
model could read; reference one and it registers itself, with no change
to your code. More in [packages and models](docs/packages.md).

## Quick start

```csharp
using RecursiveAI.OneContact;
using RecursiveAI.OneContact.Extraction;

// Phones: libphonenumber's results, every format.
PhoneNumber phone = PhoneNumber.Parse("(202) 456-1111", Region.US);
Console.WriteLine($"{phone.E164} | {phone.Format(PhoneFormat.International)} | {phone.Type}");

// Email: a faithful canonical form, and a key that matches the same mailbox.
EmailAddress email = EmailAddress.Parse("\"J. Smith\" <J.Smith+crm@GoogleMail.com>");
Console.WriteLine($"{email.Canonical} | key {email.Key} | {email.Flags}");

// Addresses: free text in, the postal authority's style out.
PostalAddress address = PostalAddress.Parse("1 main street apt 4, springfield, va 22162");
Console.WriteLine(address.ToString(AddressStyle.Postal, AddressLayout.SingleLine));

// Names: parts, casing restored.
PersonName person = PersonName.Parse("DR. MARÍA JOSÉ GARCÍA LÓPEZ", Region.Parse("ES"));
Console.WriteLine($"{person.Prefix.Text} | {person.Given.Text} | {person.Family.Text} | {person.SecondFamily.Text}");

// Matching: the same key means the same contact.
Console.WriteLine(Contacts.SameKey("(202) 456-1111", "+1 202-456-1111", Region.US));

// Extraction (RecursiveAI.OneContact.Extraction): records from text or web pages.
ExtractResult note = new ContactExtractor().ExtractText("Name: Jo Smoke\nTel: +1 202 555 0145\njo@example.com");
foreach (var r in note.Records)
    Console.WriteLine($"{r.Kind}: {r.Name?.Text} | {r.Phones[0].Text} | {r.Emails[0].Text}");
```

It prints:

```
+12024561111 | +1 202-456-1111 | FixedLineOrMobile
J.Smith+crm@googlemail.com | key jsmith@gmail.com | FreeProvider, HasDisplayName
1 MAIN ST APT 4, SPRINGFIELD VA 22162
Dr. | María | García | López
True
Person: Jo Smoke | +1 202 555 0145 | jo@example.com
```

## Where to go

- **Using it:** [all documentation](docs/index.md), by kind:
  [phones](docs/phones.md), [email](docs/email.md), [web addresses](docs/web.md),
  [addresses](docs/address-structural.md), [names](docs/names.md),
  [companies](docs/company-names.md), [extraction](docs/extraction.md).
- **Coming from libphonenumber, libpostal, python-nameparser or
  probablepeople:** [the migration guide](docs/migrating.md).
- **Packages, trained models, NativeAOT:** [packages and models](docs/packages.md).
- **Evidence:** [results](docs/results.md): exact agreement with the
  references, speed against each alternative (including where OneContact
  is slower), sizes, and the trained models country by country.
- **Building from source:** [docs/building.md](docs/building.md).
- **What changed:** [CHANGELOG.md](CHANGELOG.md).

## License

Licensed under either of [MIT](LICENSE-MIT) or [Apache-2.0](LICENSE-APACHE)
at your option. Copyright (c) Recursive AI, LLC. Third-party data is listed
in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
