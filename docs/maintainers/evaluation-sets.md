# Evaluation sets and baselines

How the real-text evaluation sets for United States and Canadian addresses and names are built, labelled and scored, and how the
reference parsers are run on them. The sets themselves hold text copied from public web pages, including personal data, so they are
kept private: only the tools, the method and aggregate scores are published.

## Where the text comes from

Common Crawl, one pinned crawl (`CC-MAIN-2026-43`), through the public index and WARC byte ranges only.

1. `tools/Eval/crawl/select-pages.py` reads the crawl's `cluster.idx` and draws random index blocks (fixed seed): from `.com`, `.org`,
   `.net`, `.us`, `.edu`, `.gov`, `.biz` and `.info` hosts for the United States, from `.ca` hosts for Canada. From each block it keeps
   HTML captures with status 200 whose path suggests contact, about, team, staff or location content, or the site root (footers),
   at most two pages per host per block.
2. `fetch-pages.py` reads those captures from the WARC files and stores each page's visible lines (scripts, styles and elements marked
   hidden are skipped; block elements and `<br>` start a new line). Pages are fetched in a fixed shuffled order, politely, with
   back-off; the run is resumable.
3. `extract-candidates.py` finds address and name strings **as they appear** and draws a diverse sample.
   - A page counts as US when it holds a US state with a ZIP code, as Canadian when it holds a province with a postal code. Names are
     taken only from such pages.
   - An address candidate is the line holding the postal code plus up to three preceding lines (stopping at the street line), the
     following country line if there is one, trimmed after the postal code. Text is never edited otherwise.
   - A person candidate is a short capitalized line followed by a role line, or carrying a title or credential; a company candidate is
     a copyright-line name, a JSON-LD organisation name or the `og:site_name` value.
   - The sample is stratified by the rarest of: PO box or rural route, unit, multi-line, single line, upper case, directional, hyphenated
     number, French (Canada); persons by plain, titled, French; companies by legal form or none. At most two candidates per host.
   A second, smaller draw (`select-pages.py ... balanced`) tops up the United States pages, drawing blocks evenly across the host TLDs.
   `freeze-sets.py` then writes each gold file in canonical form (lines sorted by id, sorted keys, compact JSON) and a manifest with
   each file's role (`eval`), item count and SHA-256; training code must load only `train` and `dev` files.
4. The reviewer reads every drafted item, with the rules' pre-label beside it, and corrects it (`tools/Eval/labeling.py`). Items that are
   not an address or a name are dropped. No hosted model labels anything.

Because the rules' pre-label is the starting point of the adjudication, the rules' own scores on these sets are optimistic: items the
reviewer accepted unchanged count as agreement. Scores of the reference systems are not affected, since they never saw the pre-label.
Strings that turned out not to be addresses or names, glued page text, near-duplicates of another item and ambiguous layouts were dropped.
No several-people string survived the review in the United States and Canadian samples, so that class is not measured here.

Each gold item keeps the WARC filename, offset and length of its page, who labelled it, and whether the rules' pre-label was accepted
unchanged (`rules_agreed`).

## Label sets

### Addresses

Values are the text as written in the input, a substring (punctuation at the ends trimmed). Scoring compares them folded: accents
removed, case folded, only letters and digits kept.

| Label | Content |
|---|---|
| `recipient` | an organization, person or building name written with the address |
| `house_number` | the primary number, with a letter suffix or hyphenated form (`112-10`); in a Canadian `10-123 Main St` it is `123` |
| `road` | the street as one span: directional, name, type, directional |
| `unit` | unit designator and number, floor, suite, `bureau`, `local`, a Canadian number before the civic number |
| `po_box` | PO box, `CP`, rural or highway contract route, general delivery, with its station |
| `city`, `state`, `postcode`, `country` | as written |

Fine parts, scored only for systems that supply them: `pre_directional`, `street_name`, `street_type`, `post_directional`.

### Names

Classes: `person`, `company`, `multiple` (several people in one string), `unknown` (not a name). One label per white-space word:
`T` title, `G` given, `M` middle, `F` family (a particle belongs to the family name), `S` generational or professional suffix,
`N` nickname, `B` company base, `L` legal form, `O` other.

## Scoring

`tools/Eval/score.py` prints counts, scores and 95% intervals only.

- **Field F1** (addresses): micro-averaged over items; a predicted field is right when label and folded value equal the gold's.
- **Full-parse accuracy**: the share of items whose predicted labels and values equal the gold's exactly.
- **Token accuracy** (names): the share of words, over person and multiple-person items, whose label is right; predicted parts are
  matched to words by text, in order. Company token accuracy likewise over company items.
- **Classification accuracy**: the share of items with the right class.
- **Intervals**: percentile bootstrap over items, 1000 resamples, seed 20261105, the same resamples for every system so differences to
  the reference system are paired.

Coarse labels (the ones libpostal can produce) are scored for every system; fine rows exist for systems that report street parts.

## Reference systems

| System | Version | How it is run |
|---|---|---|
| libpostal | 1.1.4 (conda-forge binary package, MIT) with its own parser model (data v1.0.0) | `postal.parser.parse_address`, via `tools/Oracles/LibPostal` |
| libpostal with Senzing's parser model | libpostal-data v1.2.0 `parser.tar.gz` (repository licence Apache-2.0) | the same, with the parser files replaced |
| probablepeople | 0.5.6 | `tools/Oracles/Names/run-eval-names.py` |
| python-nameparser | 2.8.2 | the same; it has no classification, so only token accuracy applies |
| OneContact rules | this repository | `tools/Eval/Rules` |

The libpostal label mapping is written at the top of `run-libpostal.py`; the probablepeople and python-nameparser mappings at the top of
`run-eval-names.py`. Multi-line input reaches libpostal with its lines joined by `, `.

`tools/Eval/smoke.sh <dir>` runs the whole pipeline over the synthetic sets in `testdata/` (no real data) to check the tools.

## Fresh sets: names (US, Canada), Romanian and Mexican addresses, several-people strings

The first name sets above were used to choose a training mix (variants were scored on them), so they are retired for gating: their manifest
carries `status: touched` and the sets stay only for history. Three new sets were drawn the same way, from the same crawl, before any model was
scored on them.

| Set | Items | Source of pages |
|---|---|---|
| United States names | 271 (155 person, 112 company, 4 several people) | 110 balanced United States blocks, seed 5050 |
| Canada names | 307 (184 person, 120 company, 3 several people) | 90 `.ca` blocks, same draw |
| Romanian addresses, plus 9 several-people strings | 141 | 400 `.ro` blocks, seed 5051 |
| Mexican addresses, plus 12 several-people strings | 144 | 400 `.mx` blocks, seed 5051 |

How they differ from the first draw:

- **No host or URL is reused.** `tools/Eval/fresh/exclude.py build` lists every host and URL of every page store and exclusion list under the
  private evaluation folder (the Tier 1, extraction and all Tier 2 sets); the selection scripts skip those hosts (`EXCLUDE_HOSTS` for
  `select-pages.py`, the exclusion file argument of the Tier 2 selector). `exclude.py check` then reads each frozen set's gold items back to their
  pages and counts hosts and URLs found in the older stores or in another new set. The answer for all four new sets is 0 hosts and 0 URLs.
- **Names:** two drafts from the same page pool (`extract-candidates.py`, seeds 5052 and 5054; the second excludes every string of the first
  and the fixed cap of two persons per host applies to each draft), then the same adjudication. Items were dropped when they were page furniture,
  glued strings, a single word, an organization written as a person or an obvious duplicate; nothing was padded to reach a count.
- **Several people in one string** (`tools/Eval/fresh/extract-multi.py`): short lines of the form `A and B Family`, `Mr. & Mrs. A Family`,
  `Tom & Diane Family`, where each side opens with a title or a common given name (a short list of our own, extendable per language through
  `GIVEN_EXTRA`), so navigation labels such as "Boards & Committees" never reach the draft. Few pages write couples this way: the United
  States and Canada pages gave seven, Romanian pages nine and Mexican pages twelve, and those are all the sets hold. Labels: `G O G F` for
  `Tom & Diane Miller`-shaped strings, one label per word, `O` for the joining word. The Romanian and Mexican sets hold these strings only
  (class `multiple`); they have no person or company items.
- **Addresses (Romania, Mexico):** the Tier 2 south selector and drafter (`select-pages.py`, `extract-candidates.py`, `draw.sh`), the rules'
  hinted pre-label, then adjudication with `tools/Eval/fresh/addcorr.py`, which turns a reviewer's short list into `labeling.py` corrections.
  Conventions are those of the first Romanian and Mexican sets: the road keeps its type; `nr.` and `C.P.` words are outside the house number
  and the postal code (digits only); a county is the state without `jud.`; sector, colonia and alcaldía text is unlabelled unless it is the only
  locality; a village given with a house number and no street is the road; `bl.`, `sc.`, `ap.`, `Piso`, `Int.` go to `unit`; `C.P. n` is a
  post-office box in Romania. Near-duplicate addresses written on different pages were kept once.
- **Freezing:** `freeze-sets.py` writes each gold file in canonical form and a manifest with item counts and SHA-256 values; no model or
  reference system was run on a set before it was frozen.

`tools/Eval/fresh/score-fresh.sh` scores one set against the installed references (libpostal with its own model, libpostal with Senzing's model, probablepeople,
python-nameparser, cleanco), the rules, and the rules with the shipped Tier 1 + Tier 2 model; it prints aggregates only. The libpostal and Senzing
rows run without a country, as in the first rows of these sets; the rules and model rows are given both with and without the country hint.

## Fresh sets: addresses of eight countries tuned in development

The first address sets of Spain, the Czech Republic, Slovakia, Belgium, Switzerland, Croatia, Germany and the Isle of Man were scored many
times while the no-hint country rules were being developed, so their manifests carry `status: touched` for those files; they stay for history.
Eight new sets were drawn for gating, from the same crawl (the Isle of Man set also from the crawl before it, `CC-MAIN-2026-39`, because the
`.im` hosts of `CC-MAIN-2026-43` held only a handful of new addresses) and frozen before any rules, model or reference system was run on them.

| Set | Items | Hosts | Blocks drawn (seed 5300 unless noted) |
|---|---|---|---|
| Spain | 132 | 127 | 50 `.es` |
| Czech Republic | 131 | 127 | 60 `.cz` |
| Slovakia | 134 | 130 | 60 `.sk` |
| Croatia | 133 | 129 | 60 `.hr` |
| Belgium | 112 | 110 | 45 `.be` |
| Switzerland | 122 | 120 | 80 `.ch` |
| Germany | 123 | 117 | 45 `.de` |
| Isle of Man | 25 (7 + 18) | 24 | every `.im` block of `CC-MAIN-2026-43`, then of `CC-MAIN-2026-39` (seed 5301) |

The Isle of Man set is small and its rows have wide intervals; nothing was added to reach a count.

- **Tools:** `tools/Eval/fresh/draw-addresses.sh` (select, fetch, draft and pre-label; at most two fetch threads), `more-drafts.sh` (more
  drafts from stored pages, with every earlier text filtered out), `gold.sh` (gold file from the first N reviewed drafts), `check-addresses.sh`
  (overlap check) and `score-addresses.sh` / `summarize-addresses.py` (one baseline scoring).
- **No host or URL is reused.** The exclusion list is built by `exclude.py build` over every page store and exclusion list of every older set
  (Tier 1, extraction, all Tier 2 sets, the earlier fresh sets) plus the host list of another job that crawled the same index for training
  text. `check-addresses.sh` then reads each gold item back to its page and counts hosts and URLs found in the older stores or in another new
  set: **0 for all eight sets**. (The first check found two German pages: the Tier 2 selector compared hosts without removing a leading
  `www.`; the selector now removes it, and the two items were dropped.) No set has more than two items from one host.
- **Labelling:** agent adjudication over the rules' hinted pre-label, no hosted model. Each draft item was read; items that were page
  furniture, a telephone or bank number, a foreign address, two addresses in one string, a sentence with an address inside, a repeat of
  an address already kept, or mis-encoded text were dropped. Conventions are those of the older set of the same country: the road keeps its type
  word; a village given with a house number and no street is the road; district, quarter and estate text is unlabelled unless it is the only
  locality; building names are the recipient; a Spanish or Italian province written after the place is the state; a post-office box keeps its
  label word; postcode digits only (the scorer drops a `CH-`, `D-`, `B-` letter prefix); the Belgian `bus`/`bte` and the Spanish floor and door
  text are the unit.
- **Rules seeded the gold:** the share of items whose gold equals the rules' pre-label is 59% (Spain) to 84% (Slovakia), and 44% for the Isle of Man, so rules rows are
  optimistic in the same way as in the older sets.
- **Baseline scoring** (`score-addresses.sh`): the rules and the rules with the shipped Tier 1 + Tier 2 model, each with and without the country as
  a hint, against libpostal 1.1.4 and the same parser with Senzing's model, each run three ways: without a country, with the item's country in
  the binding's documented `country` keyword, and with the country's English name appended to the text (not appended when the text already has
  it; the country field of the parse is then the one parsed from the page's own text). Observed: the `country` keyword changes nothing in the
  parser's output (identical output on every item of all eight sets), and the binding refuses a country given without a language, so the
  language is passed as the empty string. No-hint rows are compared with the no-country parser, hinted rows with the country-name parser, and
  also with the no-country parser, because appending the name sometimes lowers its score.

## Fresh sets: addresses of nine countries scored while the models were chosen

The first address sets of the United States, Canada, Great Britain, Jersey, Guernsey, Ireland, Denmark, Estonia and Austria (the Austrian no-hint
rows) were scored while rules, models and wiring were chosen, so their manifests carry `status: touched` for those files; they stay for history.
Nine new sets were drawn for the model rows from crawl `CC-MAIN-2026-47` (seed 7000; evaluation only) and frozen before any rules, model or
reference system was run on them.

| Set | Items | Hosts | Draw | Items equal to the rules' hinted reading |
|---|---|---|---|---|
| United States | 250 | 230 | 100 blocks, `.com .org .net .us .edu .gov .biz .info` drawn evenly | 92% |
| Canada | 244 | 224 | 60 `.ca` blocks | 84% |
| Great Britain | 138 | 127 | 50 `.uk` blocks | 59% |
| Ireland | 117 | 113 | 50 `.ie` blocks | 43% |
| Denmark | 138 | 130 | 60 `.dk` blocks | 87% |
| Estonia | 170 | 161 | every `.ee` block | 74% |
| Austria | 142 | 135 | 60 `.at` blocks | 67% |
| Jersey | 11 | 10 | every `.je` block | 55% |
| Guernsey | 2 | 2 | every `.gg` block | 50% |

Jersey and Guernsey are tiny: all their captures in this crawl and the one before it (`CC-MAIN-2026-43`, hosts of the older sets left out)
were read, and nothing was added to reach a count. Their rows have no usable interval and are reported as counts only.

- **Tools:** `tools/Eval/fresh/draw-addresses.sh` now also draws `US CA GB JE GG IE DK EE AT` (a `:<pages>` suffix caps the pages fetched for a
  country; `crawl/fetch-pages.py` honours `FETCH_TOTAL`), `check-addresses.sh` checks overlap, `agreement.py` prints the last column.
- **No host or URL is reused.** The exclusion list is built by `exclude.py build` over every page store and exclusion list of every older set
  (Tier 1, extraction, all Tier 2 sets, the earlier fresh sets) plus the host list of the training crawl of span data. `check-addresses.sh` then
  reads each gold item back to its page: **0 host overlaps, 0 URL overlaps and 0 overlaps between the nine sets**. No set has more than two
  items from one host.
- **Labelling:** agent adjudication over the rules' hinted pre-label, no hosted model; the British Isles sets are read over the layout
  pre-label of `tier2-b/prelabel.py` as their older sets were, and their last column is against the rules' own reading. Conventions are those
  of each country's older set: United States and Canada road keeps its type word and directionals, a unit is the part after `Suite`, `Unit`,
  `#` or a leading `unit-` number, a post-office box keeps its label word, a state is written as on the page; British Isles county as state,
  building and estate names as recipient, post town as city; Danish `st.`/`th.`/floor text as unit; Estonia: road keeps `tee`, `mnt`, `pst`, `tn`,
  the town is the city, a county (`maakond`) is the state only when written apart, rural municipality and village names are unlabelled;
  Austria: postcode digits only (`A-` dropped), a house number keeps its stair and door slashes in one field (`22/29`), `Top`, `Tür` and
  floor text as unit. Items that were page furniture, copyright lines, a telephone number run into the address, foreign addresses,
  two addresses in one string, or repeats of an address already kept were dropped; items left unread were not used.
- **Rules seeded the gold,** as the last column shows, so rules rows are optimistic.
