# Trained rows for the model packages: sets, references and method

The model packages (`.Models.Tier1`, `.Models`, `.Models.Accurate`) ship only if their trained rows are within measured noise of the best
reference, or at or above the rising floor where no reference supports the row (`docs/maintainers/evaluation-sets.md` describes the sets;
the bar is stated in the project's measurement rules). This page records which frozen sets gate which rows, how the reference predictions
were produced and pinned, and one information row. The results table follows once our predictions are scored with the shipped weights.

Everything here is aggregate: set sizes, hash prefixes, scores and intervals. Item text, gold labels and predictions stay in the private
evaluation folder.

## Sets

`tools/Eval/rows/sets.tsv` lists every frozen set file with its item count, the first eight hex digits of its SHA-256, a status and a note.
Status: **gating** (never used to tune anything), **gating-hinted** (the hinted rows gate; the no-hint rows were diagnosed on the set),
**touched** (scored while rules or models were being chosen, so a row that only has this set cannot gate), **superseded** (a fresh set
replaces it), **retired** (kept for history).

| Set | Files | Status |
|---|---|---|
| Tier 1 first draw (`t1`, 2 address + 2 name) | US 229 / CA 231 addresses; US 203 / CA 208 names | addresses **touched** (the three policy candidates were scored on them); names **retired** |
| Tier 1 names, fresh (`u50n`) | US 271, CA 307 | **gating** |
| Romanian and Mexican, fresh (`u50r`) | RO 141 / MX 144 addresses; RO 9 / MX 12 several-people strings | **gating** |
| Tier 2 group A (`u31`) | FR 101, DE 117, NL 117, BE 95, AT 90, CH 99, LU 92, LI 117, MC 38 addresses; 36–82 names each | FR NL LU LI MC gating; AT **gating-hinted**; DE BE CH **superseded**; names gating |
| Tier 2 group B (`u32`) | GB 142, JE 51, GG 24, IM 59, IE 92, ES 69, PT 55, IT 60, MT 49, SM 61, VA 6, AD 46 addresses; 18–105 names | PT IT MT SM VA AD gating; GB JE GG IE **touched**; IM ES **superseded**; names gating |
| Tier 2 C-north (`u33`) | DK 81, SE 49, FI 103, NO 85, IS 40, EE 91, LV 66, LT 19 addresses; 20–55 names | SE FI NO IS LV LT gating; DK EE **touched**; names gating |
| Tier 2 C-south (`u34`) | PL 128, CZ 92, SK 121, SI 114, HR 116, HU 103, RO 28, MX 27, AU 123 addresses; 44–87 names | PL SI HU AU gating; CZ SK HR RO MX **superseded**; names gating |
| Fresh addresses of eight countries (`u53`) | ES 132, CZ 131, SK 134, HR 133, BE 112, CH 122, DE 123, IM 25 | **gating** |
| Extraction (`extraction/frozen`) | 119 web pages (1,098 fields), 115 CRM/UGC texts (183 fields) | **touched** (see below) |

Reasons for the touched marks, from the records of the work that used the sets:

- **Tier 1 addresses:** the policy candidates (model decides rule-unknown names only; default-person override; administrative-area repair) were compared on them.
- **GB, JE, GG, IM, IE, EE:** the British Isles and Estonian inference rules were developed and scored on them (`british-isles-estonia-rows.md`).
- **DK:** scored twice; a rule was tightened between the two scores.
- **ES, CZ, SK, HR, BE, CH, DE, IM (older sets):** scored many times while the no-hint country rules were developed; the fresh `u53` sets replace them.
- **AT, no-hint rows only:** per-label diagnosis of the no-hint reads.
- **PL:** the slash house-number scoring convention was chosen after the first PL score. It applies to every system, gold included; it stays documented.
- **PT IT MT SM VA AD (and ES, IE):** the southern-European web-form rules were written after reading failures; if those readings came from these sets the rows are touched. Marked gating here because the records do not say so; to be confirmed.
- **Extraction:** the span model's cut and its plain-text-only wiring were chosen after seeing these rows, and the earlier rules rewrite scored them twice.

### Which set gates which row (proposal)

- **Address field F1 and full parse, hinted and no hint:** the set marked gating for the country. Countries with **no** gating set:
  **US, CA, GB, JE, GG, IE, DK, EE** need a fresh draw; **AT** needs one for its no-hint rows. IM (n=25), VA (n=6), LT (n=19), MC (38) and the Mexican and Romanian several-people name sets (12, 9) gate on a floor only because of their size.
- **Names (person tokens, company tokens, class, legal form):** US and CA on the fresh name sets (`u50n`); every other country on its own Tier 2 name set; Romanian and Mexican several-people strings only as an information row (nine and twelve items).
- **Extraction:** a fresh web and CRM/UGC draw, or the touched rows reported as information.

## Reference predictions

`tools/Eval/rows/refs.sh <out>` runs every reference over every non-retired set file in `sets.tsv`, 92 set files and 380 prediction files; the
file hashes are in `refs.sha256` in that folder (its own SHA-256 is `4f0c85ae8a730994b46a5acd9494e0b18a66ab6482c6f80db5891ce481b50166`).

| System | Pin | Configuration |
|---|---|---|
| libpostal | 1.1.4 (conda-forge build `h96aee8b_0`) with `postal` 1.1.10; parser data `crf` 6823895f…, `phrases` f601c7a1…, `postal_codes` 874234e9…, `vocab` 01efac50… | `run-libpostal.py`, two modes: **no country** (the text only), and **country-text** (the country's English name appended unless the text already has it) |
| Senzing parser | `parser-senzing-1.2.0.tar.gz` 8d6379aa…; `crf` e44b308e…, `phrases` 739643ea…, `postal_codes` 7c5b20c5…, `vocab` 962a985f… | same two modes, through the same libpostal library |
| probablepeople | 0.5.6 | `run-eval-names.py` |
| python-nameparser | 2.8.2 | the same |
| cleanco | 2.3 | the same, through its documented `basename()` |
| libphonenumber `findNumbers` | jar 9.0.43 (sha256 54a0d94c…), VALID leniency | `Oracles/Extraction/Matcher.java` |
| Microsoft.Recognizers.Text.Sequence | 1.8.13 | phone, email and URL finders |
| spaCy | 3.8.18 with `en_core_web_trf` 3.8.0 (wheel 272a31e9…) | `Oracles/Extraction/run-spacy.py`, PERSON and ORG, texts cut at 100,000 characters |

Hinted rows gate on the better of the two libpostal modes (no country, country-text) and no-hint rows on the no-country mode. libpostal's
`country=` keyword has no effect on its output (recorded experiment), so it is not run.

**Reused or re-run.** The libpostal and Senzing no-country files, and the three name-system files, of all 92 set files were produced again
for this table and compared byte for byte with the files stored next to the sets by the earlier runs: all 226 pairs are identical, so the
earlier files are valid under the same pins. The country-text files exist only here for most sets (the first eight countries of the fresh
draw had them already, and again match). The extraction reference files (jar, Recognizers, spaCy) are the stored files from the extraction
set's first baseline run, copied unchanged: their ids equal the frozen gold's ids and the gold's content equals the frozen files'; they
were not produced again because the Java and PyTorch installs were no longer runnable on the machine when this was done (their
launcher directories were missing). The installs were restored afterwards with `tools/Oracles/install.sh` (below), and one stored input of each system was re-run: the jar on both extraction sets, spaCy on the text set, one name set and one address set (libpostal and Senzing) all reproduce the stored predictions byte for byte.

## Reference installs

`tools/Oracles/install.sh` installs or repairs every reference system (Temurin 21.0.13+9 checked against Adoptium's published SHA-256; the six jars checked against their pinned SHA-256; python-nameparser 2.8.2, probablepeople 0.5.6 and cleanco 2.3 at their wheel hashes; spaCy 3.8.18 with `en_core_web_trf` 3.8.0 (wheel 272a31e9…35bf5); micromamba 2.10.0 with libpostal 1.1.4 build `h96aee8b_0` and `postal` 1.1.10) and prints one version line each. The executables of the Python environments, the conda environment and the JDK had disappeared from the evaluation machine while their libraries stayed; the cause was not found (no log names them; the machine's scheduled clean-ups list other folders).

## Information row: OneNLP 1.0's entities on the extraction sets

Not a gate and nothing ships from it. OneNLP 1.0.0's English fast-tier model (`RecursiveAI.OneNlp.Models.English`) and its distilled
multilingual model (`RecursiveAI.OneNlp.Models.Multilingual`, English) read each item's visible text; PER becomes person and ORG becomes org.
Value F1, mentions in visible text, 95% intervals from the extraction scorer (1000 paired resamples, seed 20261105); the difference is to
spaCy 3.8.18 + `en_core_web_trf` 3.8.0 on the same text. `tools/Eval/NerInfo` produces the predictions.

| Set | Type | spaCy trf | OneNLP English | vs spaCy | OneNLP multilingual | vs spaCy |
|---|---|---|---|---|---|---|
| Text (115 items) | person (gold 20) | 61.29 [45.83, 75.76] | 32.26 [15.38, 48.48] | −29.03 [−47.78, −13.90] | 50.00 [31.58, 65.63] | −11.29 [−25.90, +1.75] |
| Text | org (gold 38) | 32.86 [21.33, 46.43] | 6.38 [0.00, 13.46] | −26.47 [−39.85, −14.58] | 24.69 [11.24, 37.68] | −8.17 [−25.44, +7.94] |
| Web (119 pages) | person (gold 15) | 8.41 [3.70, 13.97] | 6.80 [2.33, 12.55] | −1.61 [−4.76, +1.13] | 12.37 [5.48, 20.73] | +3.96 [+0.74, +7.44] |
| Web | org (gold 69) | 10.95 [8.26, 14.50] | 3.67 [1.69, 5.98] | −7.29 [−10.82, −4.57] | 12.65 [9.32, 16.42] | +1.70 [−2.19, +4.83] |

Our rules-only text person is 40.0 and the best of our models 41.0 (spaCy 61.3). OneNLP's multilingual model reads 50.0 there, inside the
interval of spaCy's difference but below it, and above the rules; its English fast tier is clearly worse than spaCy on text. On web pages the
multilingual model's person row is above spaCy's (both very low: the gold holds 15 persons on 119 pages and every system over-predicts on page
furniture). The sets are touched, so these rows inform a decision and gate nothing.

## Results

The table of our scores with the shipped weights is added when the weights run on OneNLP 1.0.
