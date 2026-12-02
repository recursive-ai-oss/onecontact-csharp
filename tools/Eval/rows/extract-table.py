#!/usr/bin/env python3
"""Writes the extraction rows of one set as a markdown table and a TSV from the scorer's JSON (aggregates only).

usage: extract-table.py --dir <folder with scores-<set>-<mentions>-<reference>.json> --set web|text --out table.md --tsv rows.tsv
One row per type and configuration: value F1 with its interval, the best reference among those that produce the type (highest point score), the
difference to it with its paired interval, and the verdict (above / within / losing; types with no reference are information). The OneNLP
models are listed as information references and never decide the best reference.
"""
import argparse
import json
import os

REFS = {"phone": ["libphonenumber", "recognizers"], "email": ["recognizers"], "website": ["recognizers"], "person": ["spacy"], "org": ["spacy"], "address": [], "record": []}
CFGS = ["rules", "tier1", "models", "accurate"]


def verdict(ci):
    lo, hi = ci
    return "above" if lo > 0 else ("losing" if hi < 0 else "within")


def find(rows, metric, system):
    return next((x for x in rows if x["metric"] == metric and x["system"] == system), None)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dir", required=True)
    ap.add_argument("--set", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--tsv", required=True)
    a = ap.parse_args()
    d, s = a.dir, a.set
    refj = {r: json.load(open(os.path.join(d, f"scores-{s}-text-{r}.json"))) for r in ("libphonenumber", "recognizers", "spacy")}
    base = json.load(open(os.path.join(d, f"scores-{s}-text-rules.json")))
    allm = json.load(open(os.path.join(d, f"scores-{s}-all-rules.json")))
    md = [f"| Type ({s}) | Mentions | Config | Value F1 [95% CI] | Gold | Best reference | Difference [95% CI] | Verdict |", "|---|---|---|---|---|---|---|---|"]
    tsv = ["set\ttype\tmentions\tconfig\tgold\tvalue_f1\tci_lo\tci_hi\tbest_ref\tbest_ref_f1\tdiff\tdiff_lo\tdiff_hi\tverdict"]
    for t in REFS:
        metric = "record F1" if t == "record" else f"{t} value F1"
        for mentions, table in (("text", base), ("all", allm)):
            if mentions == "all" and t not in ("record", "person", "org", "address", "website"):
                continue
            for c in CFGS:
                e = find(table, metric, c)
                if not e:
                    continue
                best = None
                if mentions == "text":
                    cand = [(find(refj[r], metric, r)["score"], r) for r in REFS[t] if find(refj[r], metric, r)]
                    if cand:
                        best = max(cand)[1]
                dv, dci, vd, bs = "", "", "info", ""
                if best:
                    ce = find(refj[best], metric, c)
                    v = ce["vs_" + best]
                    dv, dci, vd, bs = v["diff"], v["ci95"], verdict(v["ci95"]), find(refj[best], metric, best)["score"]
                md.append(f"| {t} | {mentions} | {c} | {e['score']:.2f} [{e['ci95'][0]:.2f}, {e['ci95'][1]:.2f}] | {e.get('gold', '')} | " +
                          (f"{best} {bs:.2f} | {dv:+.2f} [{dci[0]:+.2f}, {dci[1]:+.2f}] | {vd} |" if best else " |  | information (no reference) |"))
                tsv.append("\t".join(str(x) for x in (s, t, mentions, c, e.get("gold", ""), round(e["score"], 2), round(e["ci95"][0], 2), round(e["ci95"][1], 2), best or "", bs if best else "", round(dv, 2) if best else "", round(dci[0], 2) if best else "", round(dci[1], 2) if best else "", vd)))
    open(a.out, "w", encoding="utf-8").write("\n".join(md) + "\n")
    open(a.tsv, "w", encoding="utf-8").write("\n".join(tsv) + "\n")


if __name__ == "__main__":
    main()
