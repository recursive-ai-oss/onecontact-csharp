# RecursiveAI.OneContact

**Phone numbers, email and web addresses, postal addresses and names for .NET: parse, normalize, match and extract them offline, in pure C#.** Phones give libphonenumber's exact results, faster; addresses are parsed and written in the postal authority's style without libpostal's 2 GB of data and native code. No network, no native code, NativeAOT and trim clean. Targets .NET 10.

```sh
dotnet add package RecursiveAI.OneContact
```

```csharp
using RecursiveAI.OneContact;

PhoneNumber phone = PhoneNumber.Parse("(202) 456-1111", Region.US);
Console.WriteLine($"{phone.E164} | {phone.Format(PhoneFormat.International)}");
// +12024561111 | +1 202-456-1111

EmailAddress email = EmailAddress.Parse("J.Smith+crm@GoogleMail.com");
Console.WriteLine($"{email.Canonical} | key {email.Key}");
// J.Smith+crm@googlemail.com | key jsmith@gmail.com

PostalAddress address = PostalAddress.Parse("1 main street apt 4, springfield, va 22162");
Console.WriteLine(address.ToString(AddressStyle.Postal, AddressLayout.SingleLine));
// 1 MAIN ST APT 4, SPRINGFIELD VA 22162
```

Every value comes back with a canonical form, a versioned comparison key for de-duplication, flags and offsets into the input. Text that can't be read with certainty is refused with a reason, never read in the wrong country. Add-ons: `RecursiveAI.OneContact.Extraction` (contact records from web pages and text), `RecursiveAI.OneContact.Phones.Geo` (geocoder, carrier, time zones) and `RecursiveAI.OneContact.Models` (trained models for the free-text addresses and names the rules leave open).

- README, with measurements against libphonenumber, libpostal and spaCy: https://github.com/recursive-ai-oss/onecontact-csharp#readme
- Documentation: https://github.com/recursive-ai-oss/onecontact-csharp/blob/main/docs/index.md
- Migrating from libphonenumber, libpostal, python-nameparser or probablepeople: https://github.com/recursive-ai-oss/onecontact-csharp/blob/main/docs/migrating.md
- Changelog: https://github.com/recursive-ai-oss/onecontact-csharp/blob/main/CHANGELOG.md

Licensed `MIT OR Apache-2.0`. Copyright (c) Recursive AI, LLC. Third-party data and its notices: https://github.com/recursive-ai-oss/onecontact-csharp/blob/main/THIRD-PARTY-NOTICES.md
