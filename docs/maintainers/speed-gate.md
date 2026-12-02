# Speed rows: method and results

How the 1.0 speed rows are measured, and the numbers of the publishable run. Rows are ours against the managed comparator, through its public API only.

## Method

- **Harness:** `bench/OneContact.Bench`, BenchmarkDotNet 0.15.8, in-process no-emit toolchain, the default job (`ONECONTACT_BENCH_JOB=default`: BenchmarkDotNet's own warm-up and iteration counts), `[MemoryDiagnoser]` on every row. Each group ran once; a group that was rerun after a code change is listed with both runs. Timings are the mean after warm-up (steady state), which is also how the extraction rows are taken.
- **Same inputs, same work:** every comparison row loops one fixed input list (`Inputs.cs`, written or seeded in the repository) through both libraries; `OperationsPerInvoke` makes the figures per item. Comparators: libphonenumber-csharp 9.0.42, MimeKit 4.18.2, `System.Net.Mail.MailAddress` (.NET 10), AngleSharp 1.9.1, Nager.PublicSuffix 3.8.0 (same list file), NameParserSharp 1.5.0, AddressParser 1.0.3 (published as a debug build, run as shipped), Microsoft.Recognizers.Text.Sequence 1.8.13 (on the page's visible text). OneHtml 1.6.0.
- **Queue:** every publishable group ran as a `wq --class bench` job, alone on the machine. Load is the 1/5/15-minute load average read before the group, every 20 s during it and after it (`tools/bench/run-rows.sh`). The first "during" sample can still show the decaying average of the previous job.
- **Accuracy beside speed** (the matched-accuracy clause): `dotnet … accuracy` and `tools/Eval.AddressGold` print agreement or accuracy of both sides on the inputs the rows time.
- **Peak memory:** `tools/bench/peak-rss.sh` runs each benchmark method alone in its own process and reads the process's peak resident set from the operating system. The figure includes the runtime and the harness (an idle runtime peaks at 32 MB on x64 and 43 MB on arm64), so only differences between the two sides of a row mean anything.
- **Differentials for tuning:** `dump-geo`, `dump-matches` and `dump-diff` (extraction, matcher, email and web answers) run on the base and the changed build; the files must be byte-identical.
- **Cold start:** `first-use <kind>` in a fresh process prints the first call's time and the working-set growth.

Machines:

| | x64 | arm64 |
|---|---|---|
| CPU | AMD Ryzen 9 7950X3D, 16 cores / 32 threads | Apple M2, 8 cores |
| OS, SDK | Linux Mint 22.3, .NET SDK 10.0.403 | macOS, .NET SDK 10.0.403 (user-local) |
| Load before, during, after | see the group table | see the group table |

## Results

Ratio = ours / comparator (below 1 is faster). Times are per operation (per item for the loops, per 1 MB text for findNumbers). Allocation is per operation; it is the same on both machines to within a few bytes, so it is given once.

| Row | x64 ours | x64 theirs | x64 ratio | arm64 ours | arm64 theirs | arm64 ratio | Allocated ours / theirs | Peak RSS x64 ours / theirs (MB) | Peak RSS arm64 ours / theirs (MB) |
|---|---|---|---|---|---|---|---|---|---|
| Phone parse | 275 ns | 390 ns | 0.71 | 324 ns | 435 ns | 0.75 | 293 B / 459 B | 129 / 128 | 94 / 92 |
| Parse and validate | 276 ns | 1,016 ns | 0.27 | 325 ns | 1,061 ns | 0.31 | 293 B / 503 B | 125 / 135 | 94 / 93 |
| Format (international, national) | 419 ns | 1,852 ns | 0.23 | 456 ns | 1,962 ns | 0.23 | 851 B / 1.7 KB | 128 / 143 | 90 / 92 |
| Number type | 0.7 ns | 560 ns | 0.00 | 1.0 ns | 633 ns | 0.00 | 0 / 67 B | 69 / 124 | 82 / 92 |
| As-you-type, per number typed | 1.47 µs | 2.87 µs | 0.51 | 1.49 µs | 3.04 µs | 0.49 | 3.05 KB / 3.93 KB | 121 / 128 | 88 / 90 |
| findNumbers 1 MB, Valid (matcher row) | 20.7 ms | 39.3 ms | 0.53 | 22.8 ms | 38.0 ms | 0.60 | 7.2 MB / 33.3 MB | 126 / 125 | 95 / 93 |
| findNumbers, Possible | 20.3 ms | 23.4 ms | 0.87 | 22.6 ms | 23.2 ms | 0.97 | 7.7 MB / 31.5 MB | 138 / 133 | 99 / 99 |
| findNumbers, Valid | 20.5 ms | 38.7 ms | 0.53 | 22.8 ms | 37.8 ms | 0.60 | 7.2 MB / 33.3 MB | (same process) | (same process) |
| findNumbers, StrictGrouping | 23.0 ms | 42.4 ms | 0.54 | 24.8 ms | 41.2 ms | 0.60 | 11.6 MB / 35.1 MB | (same process) | (same process) |
| findNumbers, ExactGrouping | 22.6 ms | 42.8 ms | 0.53 | 24.6 ms | 41.5 ms | 0.59 | 12.0 MB / 36.1 MB | (same process) | (same process) |
| Short number: valid and cost | 86 ns | 252 ns | 0.34 | 66 ns | 258 ns | 0.26 | 48 B / 64 B | 123 / 122 | 90 / 92 |
| Short number: emergency | 46 ns | 69 ns | 0.67 | 48 ns | 73 ns | 0.66 | 64 B / 32 B | 122 / 122 | 88 / 91 |
| Geocoder | 675 ns | 845 ns | 0.80 | 748 ns | 906 ns | 0.83 | 342 B / 256 B | 139 / 163 | 108 / 108 |
| Carrier | 355 ns | 677 ns | 0.53 | 390 ns | 741 ns | 0.53 | 131 B / 133 B | 137 / 139 | 107 / 107 |
| Time zones | 378 ns | 645 ns | 0.59 | 421 ns | 713 ns | 0.59 | 129 B / 216 B | 137 / 139 | 107 / 107 |
| Email, mixed (33), vs MimeKit | 127 ns | 151 ns | 0.84 | 131 ns | 161 ns | 0.81 | 205 B / 403 B | 121 / 126 | 87 / 86 |
| Email, ASCII (30), vs MimeKit | 117 ns | 136 ns | 0.86 | 121 ns | 152 ns | 0.80 | 209 B / 383 B | 120 / 123 | 86 / 85 |
| Email, IDN (3), vs MimeKit | 186 ns | 227 ns | 0.82 | 210 ns | 223 ns | 0.94 | 165 B / 608 B | 120 / 123 | 86 / 85 |
| Email, mixed, vs `MailAddress` | 127 ns | 64 ns | 1.98 | 131 ns | 87 ns | 1.50 | 205 B / 109 B | 121 / 118 | 87 / 85 |
| Email, ASCII, vs `MailAddress` | 117 ns | 64 ns | 1.85 | 121 ns | 85 ns | 1.43 | 209 B / 107 B | 120 / 118 | 86 / 85 |
| Email, IDN, vs `MailAddress` | 186 ns | 66 ns | 2.82 | 210 ns | 86 ns | 2.45 | 165 B / 128 B | 120 / 118 | 86 / 85 |
| URL vs AngleSharp | 341 ns | 338 ns | 1.01 | 337 ns | 359 ns | 0.94 | 657 B / 604 B | 125 / 125 | 91 / 86 |
| Public suffix vs Nager | 237 ns | 989 ns | 0.24 | 259 ns | 895 ns | 0.29 | 537 B / 2.5 KB | 123 / 122 | 90 / 89 |
| Person name vs NameParserSharp | 2.28 µs | 3.24 µs | 0.70 | 2.10 µs | 2.87 µs | 0.73 | 6.5 KB / 8.0 KB | 127 / 143 | 96 / 88 |
| US address rules, country given, vs AddressParser | 1.59 µs | 15.5 µs | 0.10 | 1.44 µs | 14.9 µs | 0.10 | 5.2 KB / 5.7 KB | 126 / 201 | 95 / 187 |
| US address rules, no country given (also infers it) | 14.9 µs | 15.5 µs | 0.96 | 15.5 µs | 14.9 µs | 1.05 | 20 KB / 5.7 KB | (as above) | (as above) |
| Extraction, text in, vs Recognizers | 750 µs | 1,471 µs | 0.51 | 694 µs | 2,062 µs | 0.34 | 1.18 MB / 0.47 MB | 143 / 130 | 112 / 95 |
| Extraction, HTML in, vs Recognizers | 1,139 µs | 1,471 µs | 0.77 | 1,036 µs | 2,062 µs | 0.50 | 1.57 MB / 0.47 MB | 151 / 130 | 122 / 95 |

Notes on the rows:

- **Email against `MailAddress`** is slower on every row. It falls under the matched-accuracy clause: agreement with the RFC verdict on 33 inputs is ours 32, `MailAddress` 30, MimeKit 31.
- **URL against AngleSharp** is 1.01× on x64 and 0.94× on arm64. The clause covers it: AngleSharp passes 503 of the 896 WHATWG test entries, ours 896.
- **US address:** the comparator reads American addresses only, so the matched row tells our parser the country (`Region.US`). Without a country our parser also works out which country the text is from, which costs about ten times as much; that row is shown for information (x64 0.96, arm64 1.05). Accuracy on the 212 US addresses of the synthetic gold set, which our own rules were written against (ours is optimistic): field 100.0 % vs 92.6 %, full parse 100.0 % vs 73.6 %. The peak-memory figure for the country-given row was measured before it existed (it is the no-country process).
- **Extraction:** recall on planted phones, emails and websites is 192/192 for both; HTML in includes the page parse, the Recognizers side reads the page's visible text.
- **Matcher:** our finder returns the same 3,478 matches as the libphonenumber jar at Valid; libphonenumber-csharp returns 3,514 (the accuracy script prints it).
- **Names:** same given and family name as NameParserSharp on 29 of 32 inputs; accuracy against gold is in the evaluation sets.
- **Peak memory:** the two sides differ by a few MB or less except where noted (our address parser without a country, the geocoder tables of libphonenumber-csharp 163 MB vs ours 139 MB, extraction pages). The loop of `Number type` is too short for the harness to grow.

## Groups: jobs and load

Each row of the table above was taken in the group shown. "Rerun" groups replaced the first run of the same rows after the matcher change below.

| Group | Rows | x64 `wq` job | x64 load before / during (min–max) / after | arm64 `wq` job | arm64 load before / during / after |
|---|---|---|---|---|---|
| 1 | phone, as-you-type, short numbers, geo | 006258 | 15.7 16.6 20.3 / 1.0–11.6 / 1.0 4.9 13.3 | 001987 | 2.28 2.21 2.03 / 2.0–2.5 / 2.32 2.21 2.09 |
| 2 | findNumbers (first run, replaced) | 006270 | 2.2 6.8 11.3 / 1.1–1.8 / 1.1 4.1 9.4 | 001988 | 2.37 2.22 2.09 / (log) / 2.01 2.20 2.11 |
| 2 rerun | findNumbers, after the matcher change | 006288 | 3.4 4.4 7.0 / 1.4–2.8 / 1.3 3.0 6.0 | 001991 | 1.86 1.71 1.68 / 1.8–2.1 / 2.09 1.91 1.77 |
| 3 | email, URL, PSL, names, address | 006274 | 1.0 4.0 9.3 / 1.0–1.2 / 1.3 2.1 6.8 | 001989 | 2.01 2.20 2.11 / 2.0 / 2.01 2.02 2.05 |
| 4 | extraction (first run, replaced) | 006276 | 1.2 2.0 6.8 / 1.2–1.3 / 1.3 1.9 6.4 | 001990 | 2.01 2.02 2.05 / 2.0–2.1 / 2.11 2.04 2.05 |
| 4 rerun | extraction, after the matcher change, OneHtml 1.6.0 on both machines | 006293 | 1.2 2.9 6.0 / 1.1–1.2 / 1.1 2.6 5.7 | 001992 | 2.09 1.91 1.77 / 2.1 / 2.07 1.95 1.79 |
| address | US address row with the country given | 006306 | 10.8 13.0 14.0 / (see the log) / 5.2 11.1 13.3 | 001994 | 1.81 1.61 1.69 / 1.8 / 1.75 1.63 1.68 |
| peak memory | one process per method | 006294 | (log) | 001993 | (log) |

The first group-1 run on x64 and the address run began while the machine's 15-minute average was still falling after earlier jobs; the 1-minute average during the groups was 1–3 on 32 logical cores (group 1: up to 11.6 in its first sample). The first findNumbers and extraction runs on arm64 (job 001988, 001990) were on OneHtml 1.6.0-preview.2 and the original matcher; they are superseded by the reruns. The arm64 findNumbers numbers of that first run showed Possible at 1.14× before the matcher change.

## Tuning

- **Phone mappers (geocoder, carrier, time zones).** A longest-prefix lookup tried every key length in turn, each a binary search plus a block decode. It now finds the block holding the largest key not after the digits and takes the last prefix in it, falling back to the length loop when that block has none; cached maps and zone lists are read without allocating a closure. Before and after in one job, x64, two repetitions each: time zones 2.74–2.82 µs to 0.60 µs, geocoder 1.47 µs to 1.09–1.10 µs, carrier 0.62–0.63 µs to 0.57–0.58 µs; answers byte-identical on 36,678 seeded lookups across every region in seven languages (`dump-geo`).
- **Number finder (findNumbers).** The candidate pattern was run by the phone pattern engine for every digit run; a scan written by hand now finds the same candidates (`PhoneCandidateScanner`; the pattern stays as the reference and a test compares the two on 400,000 random texts and on long digit runs). Matches at every leniency, three regions and two texts are byte-identical (100,805 lines, `dump-matches`), and the extraction, email and web answers are byte-identical (75,756 lines, `dump-diff`). At the first publishable run the row at the Possible leniency was 1.02× on x64 and 1.14× on arm64; it is 0.87× and 0.97× after. Every other findNumbers row also gained about 15 %.

## Cold start (fresh process each, median of 3)

| Kind | x64 first call | x64 peak working set (growth) | arm64 first call | arm64 working-set growth |
|---|---|---|---|---|
| Runtime baseline | | 32 MB (3 MB) | | 43 MB peak at idle |
| Phone parse and format | 38 ms | 37 MB (8 MB) | 20 ms | 5 MB |
| Phone geocoder and time zones | 51 ms | 47 MB (17 MB) | 26 ms | 14 MB |
| Email | 13 ms | 36 MB (7 MB) | 9 ms | 4 MB |
| URL and registrable domain | 35 ms | 40 MB (10 MB) | 19 ms | 7 MB |
| Address | 75 ms | 41 MB (12 MB) | 50 ms | 9 MB |
| Person name | 75 ms | 48 MB (19 MB) | 44 ms | 15 MB |
| Company name | 61 ms | 47 MB (17 MB) | 34 ms | 14 MB |
| Extraction, text | 235 ms | 63 MB (34 MB) | 153 ms | 31 MB |
| Extraction, HTML | 359 ms | 67 MB (38 MB) | 198 ms | 37 MB |

The x64 first-call times were taken with the machine's load average near 20 (other jobs), so they are pessimistic. The peak working set is not available from the runtime on macOS.

## Package sizes (0.6.0-preview.1 build, no model package)

| Package | Size |
|---|---|
| `RecursiveAI.OneContact` | 1.39 MB |
| `RecursiveAI.OneContact.Phones.Geo` | 1.52 MB |
| `RecursiveAI.OneContact.Extraction` | 0.21 MB |

libpostal's model and data files are about 2 GB on disk.

## 1.1: speed with a model package

What 1.1 adds is the model packages, so these rows time the same inputs as the rules-only rows above with a model package registered. The core, `.Phones.Geo` and `.Extraction` rows above are not run again. Ratio = ours / comparator (below 1 is faster).

**Method.** Same harness, job and queue as above (`ModelRows.cs`: `AddressModelRow`, `NameTierRow`, `ExtractionTierRow`; `ModelFirstUse`). A tier is loaded and registered the way a project referencing the package has it: `tier1` is `.Models.Tier1`; `models` is `.Models`; `accurate` is `.Models` with `.Models.Accurate` (the fast tier reads addresses and names, the accurate tier reads running text). Weights: `.Models` 8850e921…, Tier1 ac7b695a…, Accurate d3f78832…. Pins: OneNLP 1.0.0, OneNLP.Models.Multilingual.FrozenEncoder 1.0.0, OneModel 1.3.0, AddressParser 1.0.3, NameParserSharp 1.5.0, Microsoft.Recognizers.Text.Sequence 1.8.13, BenchmarkDotNet 0.15.8, .NET SDK 10.0.403. Allocations are per operation and the same on both machines to a few bytes.

| Row | Comparator | Ours, x64 | Ours, arm64 | Ratio x64 / arm64 | Allocated (ours; comparator) | Verdict |
|---|---|---|---|---|---|---|
| US address, country given, Tier1 / `.Models` | AddressParser 1.0.3: 15.44 µs / 15.12 µs | 18.51 / 18.44 µs | 26.73 / 26.72 µs | 1.20 / 1.19 and 1.77 / 1.77 | 9.15 KB; 5.67 KB | slower, as measured (see below) |
| same, no country given (information) | same | 33.23 / 33.19 µs | 41.45 / 41.48 µs | 2.15 / 2.15 and 2.74 / 2.74 | 23.97 KB | information |
| Person name parse, Tier1 / `.Models` (38 curated names) | NameParserSharp 1.5.0: 3.047 µs / 2.720 µs | 2.243 / 2.240 µs | 2.023 / 2.030 µs | 0.74 / 0.74 and 0.74 / 0.75 | 6.46 KB; 8.04 KB | faster on these names; clause row for ordinary names |
| Extraction from HTML, Tier1 / `.Models` / Accurate + `.Models` | Recognizers 1.8.13: 1488 µs / 2119 µs | 1.172 / 1.265 / 1.169 ms | 1.067 / 1.063 / 1.061 ms | 0.79 / 0.85 / 0.79 and 0.50 / 0.50 / 0.50 | 1.55 MB; 465 KB | faster |
| Extraction from text, Tier1 / `.Models` / Accurate + `.Models` | same | 0.791 / 0.818 / 0.784 ms | 0.715 / 0.712 / 0.700 ms | 0.53 / 0.55 / 0.53 and 0.34 / 0.34 / 0.33 | 1.17 MB; 465 KB | faster |

Rules-only rows for comparison: US address 1.595 µs x64 / 1.440 µs arm64 (0.10), names 2.297 µs x64 (0.70 / 0.73); extraction in the same two runs as the model rows, text 0.773 ms x64 / 0.694 ms arm64 (0.52 / 0.33) and HTML 1.170 ms / 1.036 ms (0.79 / 0.49).

**Extraction rows re-measured after the extraction wiring change.** With a model package referenced, extraction no longer runs the span head on text, and on web pages the name head only fills names the rules leave open. The extraction rows above replace the earlier ones (text 3.6× Tier1/`.Models` and about 105× Accurate; HTML 0.77): they are now at or below 1.0 on both machines for every tier, within a few percent of rules-only (a model package adds name classification and the model-package checks, 2–7% of the page time), so the accuracy clause is not needed for them. Accurate + `.Models` costs no more than `.Models` in extraction because the accurate tier is no longer read there. The address and name rows above did not change and are not repeated. The first x64 run of this group was taken with the 15-minute load average at 2.7 (my build had just finished and other jobs were running; the CPU was idle when the group started), a little above the machine's usual 1.0–1.3; its rules-only rows (0.773 and 1.170 ms) are 4% above the earlier quiet-machine figures (0.746 and 1.130 ms), so read the x64 times as pessimistic by about that much. The first arm64 run was spoiled by other users' builds (load to 16 during the run); the arm64 figures are the clean rerun.

**Why the US address row is slower with a model than the earlier indicative figure (0.29) and the rules-only row (0.10).** The bench program command `address-paths <tier>` (indicative, `wq --class heavy`, x64, load about 1.3) reads each of the 212 US addresses of the gold file with the country given, with and without the model registered. The rules answer all 212 on their own; the model is asked on 18 of them (8.5 %), the rows where a recipient or organization line stays as the rules wrote it. Those 18 cost about 216–225 µs each with the model, the other 194 about 1.8 µs, which gives the 18.4 µs mean: the model path is the whole of the row. AddressParser reads every address in 15.4 µs, so the row is slower once more than about 6 % of the addresses reach the model (15.4 = 1.8 + f × 215, f = 6.3 %). The gold file is built to carry hard rows (many recipient lines); on register-rendered text, where a recipient line is rare, the model is asked far less often and the same code gave 0.29. On arm64 the model path costs more (one encoder pass is about 1.5× slower there: 26.7 µs mean), which gives 1.77×. The probe's own first pass over the rules-only reading is not a figure to cite (the compiler had not settled; a second pass reads 1.5 µs, which is the benchmark's 1.6 µs); the with-model figures are.

**The clause.** The rows that count under the matched-or-better-accuracy clause: names with a model package (NameParserSharp does no classification or legal forms; on 44 gating sets ours is above its person-token accuracy on 16, ties on 15, is within noise on 11 and below on none) and, before the wiring change, text extraction with a model package (Recognizers finds phone, email and URL sequences only, no persons, organizations or addresses; no longer needed, see above). Rules-only names (0.70) stay the published names row; on ordinary names the model path is 6–8× NameParserSharp, because about a third of them reach the model's fixed per-call cost (indicative, `tools/Eval/Speed`). The curated 38-name list above rarely reaches the model, which is why its row is 0.74. The US address row is **not** covered by an agreed clause: AddressParser is US-only and less accurate on our gold (field F1 92.6 against 100 for the rules; full parse 73.6); whether it passes on that ground is not settled here.

### Model load, first call and peak memory

`tools/bench/model-load.sh`: three fresh processes per tier; load = reading the weights file and registering the tier; first calls = one address, one name and one text extraction; peak resident set from the operating system's `time` (includes the runtime and harness, 32 MB idle on x64).

| Tier | x64 load | x64 first calls | x64 peak resident | arm64 load | arm64 first calls | arm64 peak resident |
|---|---|---|---|---|---|---|
| `.Models.Tier1` | 79–81 ms | 195–208 ms | 129–131 MB | 41 ms | 175–177 ms | 108–109 MB |
| `.Models` | 84–95 ms | 198–202 ms | 141–142 MB | 50–51 ms | 176 ms | 124–125 MB |
| `.Models` + Accurate | 755–794 ms | 252–281 ms | 761–765 MB | 588–618 ms | 172–174 ms | 727 MB |

Re-measured after the extraction wiring change (the first calls and peak memory dropped because the span head is no longer loaded or run in extraction; x64 job 019145, arm64 job 002727). The earlier figures were Tier1 66–71 ms load, 251–288 ms first calls, 180 MB; `.Models` 81–83, 264–273, 240 MB; Accurate 717–762, 352–379, 840 MB (x64).

### Package sizes (1.1.0-preview.1 packs in the local feed)

| Package | Size |
|---|---|
| `RecursiveAI.OneContact.Models.Tier1` | 9.43 MB |
| `RecursiveAI.OneContact.Models` | 21.16 MB |
| `RecursiveAI.OneContact.Models.Accurate` | 9.27 MB, plus the 136 MB FrozenEncoder package it depends on |

libpostal's model and data files are about 2 GB on disk. (`.Models` weights 8850e921… are the same size within 600 bytes as the packed c5cedca0….)

### Jobs and load

| Group | Machine | wq job (remote id) | Load before / during / after |
|---|---|---|---|
| Address rows | x64 | bench 019066 (2s1k39n8) | 0.91 1.20 1.20 / 1.1–1.5 / 1.12 1.25 1.22 |
| Name rows | x64 | bench 019067 (xznh0vod) | 0.94 1.20 1.20 / 0.96–1.12 / 1.07 1.18 1.19 |
| Extraction rows | x64 | bench 019068 (vp0rqkuf) | 0.90 1.13 1.18 / 0.93–2.25 / 2.01 1.50 1.30 (another job arrived late) |
| Model load | x64 | bench 019075 (ob4breuf) | CPU idle at start; 1.47 1.34 1.26 after |
| Address paths probe | x64 | heavy 019071/019072, indicative | about 1.2–1.5 |
| Address rows | arm64 | bench (3y48f0ng) | 1.57 1.59 1.58 / 1.6–1.9 / 1.89 1.70 1.62 |
| Name rows | arm64 | bench 002721 (zvqufau0) | 1.74 1.67 1.61 / 1.7–2.0 / 2.46 1.87 1.68 |
| Extraction rows | arm64 | bench 002722 (a7hwupa0) | 1.91 1.78 1.65 / 1.9–4.1 / 3.71 2.62 2.02 |
| Model load | arm64 | bench 002723 (b66vicv9) | 3.76 2.66 2.04 before; 4.21 2.86 2.13 after |
| Extraction rows, after the wiring change | x64 | bench 019143 | 1.80 2.48 2.76 / 1.45–3.19 / 2.66 2.48 2.68 |
| Model load, after the wiring change | x64 | bench 019145 | CPU idle at start (2.66 2.48 2.68 before) |
| Extraction rows, after the wiring change, first run (spoiled) | arm64 | bench 002724 | 2.10 2.50 2.54 / 1.8–14.5 / 16.27 6.97 4.25 (other users' builds) |
| Extraction rows, after the wiring change, rerun (used) | arm64 | bench 002726 | 1.59 4.94 4.62 / 1.5–1.8 / 1.80 3.65 4.14 |
| Model load, after the wiring change, rerun (used) | arm64 | bench 002727 | 2.04 3.65 4.13 before; 1.96 3.60 4.11 after |

The Mac was not idle (load about 1.6 before every group, rising to 4 during extraction and 3.8 before the load group, from work that was not ours and that `wq` could not see), so the arm64 figures are pessimistic by some percent; the extraction text rows with models carry the widest risk. Results per group: `~/onecontact/work/bench/results/u69-*/` on each machine. x64: AMD Ryzen 9 7950X3D, 16 cores / 32 threads, `DOTNET_PROCESSOR_COUNT=4`; arm64: Apple M2, 8 cores.

### Fuzzing the model loaders (600 s each, AFL++ 4.35c + SharpFuzz 2.3.0)

Tier1: 219,347 executions, 1,535 edges; `.Models`: 106,075, 1,338 edges; Accurate (heads found, encoder shared): 1,290,532, 694 edges (most mutated inputs are refused early). 0 crashes, 0 hangs.
