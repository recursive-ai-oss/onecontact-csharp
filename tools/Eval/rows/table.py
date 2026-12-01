#!/usr/bin/env python3
"""Turns rows.py's TSV and the extraction scorer's JSON into the tables of docs/maintainers/trained-rows-1.1.md.

usage: table.py --rows rows.tsv --extract <extract dir> --mixed mixed-vs-models.tsv --out results.md [--pending LIST]
Aggregates only.
"""
import argparse
import csv
import json
import os


def f(x):
    return "" if x in ("", None) else f"{float(x):.2f}"


def ci(x):
    a = json.loads(x) if isinstance(x, str) and x else x
    return f"[{a[0]:.2f}, {a[1]:.2f}]" if a else ""


def delta(d, c):
    if d in ("", None):
        return ""
    a = json.loads(c)
    return f"{float(d):+.2f} [{a[0]:+.2f}, {a[1]:+.2f}]"


def gate_cell(r):
    if r["gate"] == "info":
        return "information (n<10 or several-people set)"
    if r["gate"] == "floor":
        if r["status"] == "set":
            return f"floor row, first value {r['floor']}"
        return f"floor {r['floor']}: {r['status']}"
    return r["verdict"]


def address_table(rows, mode):
    out = ["| Country | Set | n | Ours F1 [CI] | Best reference | Δ F1 [CI] | Verdict | Ours full parse | Best reference | Δ full parse [CI] | Verdict | Accurate alone F1 / full |",
           "|---|---|---|---|---|---|---|---|---|---|---|---|"]
    by = {}
    for r in rows:
        if r["kind"] == "address" and r["mode"] == mode:
            by.setdefault((r["country"], r["set"]), {})[r["metric"]] = r
    for (cc, key), m in sorted(by.items()):
        a, b = m["address field F1"], m["address full parse"]
        out.append(f"| {cc} | {key}{'*' if a['set_status'] == 'gating-hinted' else ''} | {a['n']} | {f(a['ours'])} {ci(a['ours_ci'])} | {a['best_ref']} {f(a['best_score'])} | "
                   f"{delta(a['diff'], a['diff_ci'])} | {gate_cell(a)} | {f(b['ours'])} | {b['best_ref']} {f(b['best_score'])} | {delta(b['diff'], b['diff_ci'])} | {gate_cell(b)} | "
                   f"{f(a['accurate_alone'])} / {f(b['accurate_alone'])} |")
    return "\n".join(out)


def name_table(rows, metric):
    out = ["| Country | Set | Config | n | Ours [CI] | Best reference | Δ [CI] | Verdict / floor | Accurate alone |", "|---|---|---|---|---|---|---|---|---|"]
    for r in sorted((r for r in rows if r["kind"] == "name" and r["metric"] == metric), key=lambda r: (r["country"], r["set"], r["config"])):
        out.append(f"| {r['country']} | {r['set']} | {r['config']} | {r['n']} | {f(r['ours'])} {ci(r['ours_ci'])} | {r['best_ref']} {f(r['best_score'])} | "
                   f"{delta(r['diff'], r['diff_ci'])} | {gate_cell(r)} | {f(r['accurate_alone'])} |")
    return "\n".join(out)


TYPES = [("phone", ["libphonenumber", "recognizers"]), ("email", ["recognizers"]), ("website", ["recognizers"]), ("person", ["spacy"]), ("org", ["spacy"]), ("address", []), ("all", ["spacy"])]


def extraction_table(d, set_, mentions="text"):
    """One row per type: each configuration's value F1, then the best reference and the shipped configurations' differences to it."""
    cfgs = ["rules", "tier1", "models", "accurate"]
    refs_json = {r: json.load(open(os.path.join(d, f"scores-{set_}-text-{r}.json"))) for r in ("libphonenumber", "recognizers", "spacy")}
    base = json.load(open(os.path.join(d, f"scores-{set_}-text-rules.json")))
    out = [f"| Type ({set_}) | gold | " + " | ".join(f"{c} [CI]" for c in cfgs) + " | Best reference | Δ rules | Δ models | Δ accurate |", "|---|---|" + "---|" * (len(cfgs) + 4)]
    for t, refs in TYPES[:-1] + [("record", [])]:
        metric = "record F1" if t == "record" else f"{t} value F1"
        cells, gold = [], ""
        for c in cfgs:
            e = next((x for x in base if x["metric"] == metric and x["system"] == c), None)
            if e:
                cells.append(f"{e['score']:.2f} [{e['ci95'][0]:.2f}, {e['ci95'][1]:.2f}]")
                gold = e.get("gold", gold)
            else:
                cells.append("")
        best, ds = "", ["", "", ""]
        cand = []
        for r in refs:
            e = next((x for x in refs_json[r] if x["metric"] == metric and x["system"] == r), None)
            if e:
                cand.append((e["score"], r))
        if cand:
            sc, r = max(cand)
            best = f"{r} {sc:.2f}"
            for i, c in enumerate(("rules", "models", "accurate")):
                e = next((x for x in refs_json[r] if x["metric"] == metric and x["system"] == c), None)
                if e and ("vs_" + r) in e:
                    v = e["vs_" + r]
                    ds[i] = f"{v['diff']:+.2f} [{v['ci95'][0]:+.2f}, {v['ci95'][1]:+.2f}]"
        out.append(f"| {t} | {gold} | " + " | ".join(cells) + f" | {best} | " + " | ".join(ds) + " |")
    return "\n".join(out)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--rows", required=True)
    ap.add_argument("--extract", required=True)
    ap.add_argument("--mixed", required=True)
    ap.add_argument("--out", required=True)
    args = ap.parse_args()
    rows = list(csv.DictReader(open(args.rows, encoding="utf-8"), delimiter="\t"))
    mixed = [l.split("\t") for l in open(args.mixed, encoding="utf-8").read().splitlines() if l]
    eq = sum(1 for m in mixed if m[4] == "identical")
    parts = []
    summ = {}
    for r in rows:
        k = (r["kind"], r["status"])
        summ[k] = summ.get(k, 0) + 1
    parts.append(f"Scored rows: {len(rows)} (address {sum(1 for r in rows if r['kind']=='address')}, names {sum(1 for r in rows if r['kind']=='name')}). "
                 f"Status counts: " + ", ".join(f"{k[0]} {k[1]} {v}" for k, v in sorted(summ.items())) + ".\n")
    parts.append(f"`.Models` with `.Models.Accurate` also referenced gives the same address and name predictions as `.Models` alone: {eq} of {len(mixed)} prediction files are byte-identical.\n")
    parts.append("### Addresses, with the country hint\n\n" + address_table(rows, "hinted") + "\n")
    parts.append("### Addresses, without a hint\n\n" + address_table(rows, "no hint") + "\n")
    for metric in ("person tokens", "company tokens", "class", "legal form", "person tokens vs NameParserSharp"):
        parts.append(f"### Names: {metric}\n\n" + name_table(rows, metric) + "\n")
    parts.append("### Extraction (information: the sets are touched)\n\n" + extraction_table(args.extract, "web") + "\n\n" + extraction_table(args.extract, "text") + "\n")
    open(args.out, "w", encoding="utf-8").write("\n".join(parts))


if __name__ == "__main__":
    main()
