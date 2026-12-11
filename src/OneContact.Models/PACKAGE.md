# RecursiveAI.OneContact.Models

An add-on to [RecursiveAI.OneContact](https://www.nuget.org/packages/RecursiveAI.OneContact): phone numbers, email and web addresses, postal addresses and names for .NET, parsed, normalized, matched and extracted offline in pure C#.

A small trained model (about 23 MB) for free-text address and name parsing in the United States, Canada, Mexico, Australia, the United Kingdom and Crown dependencies, and the Latin-script countries of Europe. One small shared encoder with an address-field head, a name-part head, a name-class head and a contact-span head, trained with OneNLP and run on OneModel. Rules run first; the model reads only what the rules leave open and never replaces a rule hit. Reference it next to `RecursiveAI.OneContact` and it registers itself; no download, no network.

- Provenance, seeds, data and hashes: <https://github.com/recursive-ai-oss/onecontact-csharp/blob/v1.1.2/src/OneContact.Models/PROVENANCE.md>
- Measured rows and the recipe: <https://github.com/recursive-ai-oss/onecontact-csharp/blob/v1.1.2/docs/models-superset.md> and, for maintainers, <https://github.com/recursive-ai-oss/onecontact-csharp/blob/v1.1.2/docs/maintainers/models-superset.md>
- Third-party notices: <https://github.com/recursive-ai-oss/onecontact-csharp/blob/v1.1.2/src/OneContact.Models/THIRD-PARTY-NOTICES.md>
- Changelog: <https://github.com/recursive-ai-oss/onecontact-csharp/blob/v1.1.2/CHANGELOG.md>
- Home: <https://recursiveai.org/onecontact/>

## Licence and data

The weights are licensed `MIT OR Apache-2.0`, with every training source credited in the package's `THIRD-PARTY-NOTICES.md`. Copyright (c) Recursive AI, LLC.

© OpenStreetMap contributors, ODbL 1.0. The address model was trained in part on OpenStreetMap addresses, which are made available under the Open Database License: <https://opendatacommons.org/licenses/odbl/1-0/>, <https://www.openstreetmap.org/copyright>. The weights are a produced work of that data (ODbL section 4.3); the data itself is not redistributed.

The weights that use no OpenStreetMap data can be rebuilt from the committed recipe (`recipes/models`, `run.sh` without an OpenStreetMap folder).

**Speed.** Parsing names with this package is slower than without it, about 6 to 8 times NameParserSharp's time (rules alone: 0.70 times). Each name the rules leave open runs the encoder, about 0.14 ms per call. It buys person, company and several-people classification and legal-form detection, with person-token accuracy at or above NameParserSharp's on the evaluation sets.
