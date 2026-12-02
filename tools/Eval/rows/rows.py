#!/usr/bin/env python3
"""Scores our predictions against the best reference system on every gating set file, per country, and writes the trained-row table.

usage: rows.py --refs <refs dir> --ours <ours dir> [--eval-root DIR] [--sets sets.tsv] [--tsv rows.tsv] [--md rows.md]
               [--status gating --status gating-hinted] [--config models|tier1]

For each set file (status in --status) this scores, with the paired bootstrap of score.py (1000 resamples, seed 20261105, the same resamples for every system):
  addresses  field F1 and full-parse accuracy (coarse labels), hinted (ours with the country hint against libpostal and Senzing, each without a country
             and with the country's English name appended) and without a hint (against libpostal and Senzing without a country);
  names      person-token accuracy (against python-nameparser and probablepeople), company-token accuracy and classification accuracy (against
             probablepeople) and legal-form detection (against cleanco).
The best reference is the one with the highest point score on that row. The difference to it has its own paired interval.
Verdict: above (the interval of the difference is above zero), within (it includes zero), losing (it is below zero). A row is a floor row when no
reference reaches 80 and ours is above every reference (the rule in the measurement notes); its verdict is then against the recorded floor, which
only rises.
Only counts, scores and intervals are written, never item text.
"""
import argparse
import csv
import json
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import score  # noqa: E402

# Floors recorded in the measurement notes (first measured on the Tier 2 sets, raised since where a later score was higher).
# The France and Liechtenstein class and company-token floors were re-based once, to the values of the weights whose encoder was retrained on the
# register and OpenStreetMap addresses; that is the only exception to "floors only rise", and a later drop with unchanged weights still fails.
FLOORS = {
    ("class", "PL"): 70.97, ("class", "CZ"): 97.70, ("class", "SK"): 100.00, ("class", "SI"): 91.67, ("class", "HR"): 87.50,
    ("class", "RO"): 97.87, ("class", "MX"): 86.27, ("class", "AU"): 82.35, ("class", "FR"): 79.31, ("class", "LI"): 76.27,
    ("person tokens", "HU"): 96.08,
    ("company tokens", "PL"): 59.84, ("company tokens", "CZ"): 90.74, ("company tokens", "SK"): 98.59, ("company tokens", "SI"): 85.71,
    ("company tokens", "HR"): 80.00, ("company tokens", "HU"): 94.81, ("company tokens", "RO"): 87.50, ("company tokens", "MX"): 91.26,
    ("company tokens", "AU"): 83.33, ("company tokens", "FR"): 62.71, ("company tokens", "LI"): 67.61,
    ("legal form", "PL"): 86.11, ("legal form", "CZ"): 100.0, ("legal form", "SI"): 96.67, ("legal form", "MX"): 100.0, ("legal form", "AU"): 100.0,
    ("address field F1 hinted", "MT"): 75.06, ("address field F1 hinted", "VA"): 76.19,
}


def verdict_of(diff_ci):
    lo, hi = diff_ci
    if lo == 0 and hi == 0:
        return "tie"
    if lo > 0:
        return "above"
    if hi < 0:
        return "losing"
    return "within (edge)" if lo == 0 or hi == 0 else "within"


def compare(per_item, stat, n, ours, refs, seed, resamples):
    """per_item: {system: tuples}. Returns a dict for ours against the best of `refs` (those present)."""
    refs = [r for r in refs if r in per_item]
    res, samples, points = score.bootstrap(per_item, stat, n, resamples, seed)
    out = {"n": n, "ours": round(100 * points[ours], 2), "ours_ci": [round(100 * res[ours][1], 2), round(100 * res[ours][2], 2)]}
    if not refs:
        return out
    best = max(refs, key=lambda r: points[r])
    d = sorted(a - b for a, b in zip(samples[ours], samples[best]))
    out.update({
        "best": best, "best_score": round(100 * points[best], 2), "best_ci": [round(100 * res[best][1], 2), round(100 * res[best][2], 2)],
        "diff": round(100 * (points[ours] - points[best]), 2), "diff_ci": [round(100 * score.pct(d, 0.025), 2), round(100 * score.pct(d, 0.975), 2)],
        "all_refs": {r: round(100 * points[r], 2) for r in refs},
    })
    out["verdict"] = verdict_of(out["diff_ci"])
    out["any_ref_80"] = any(points[r] >= 0.8 for r in refs)
    out["above_all"] = all(points[ours] > points[r] for r in refs)
    return out


def load_opt(path):
    return score.load(path) if os.path.exists(path) else None


def floor_verdict(metric, cc, row, info_only, kind):
    """Applies the floor rule. Returns (comparison verdict, floor note, gate, status).
    gate: reference | floor | info. status: pass | FAIL | set (a floor row with no recorded floor: its first value becomes the floor) | info."""
    v = row.get("verdict", "")
    if info_only or "best" not in row:
        return v, "", "info", "info"
    rec = FLOORS.get((metric, cc))
    # Address rows have a reference for every country: they use the floor rule only where one was recorded.
    # A recorded floor holds whatever the references score now: floors only rise.
    if rec is not None or (kind == "name" and not row["any_ref_80"] and row["above_all"]):
        if rec is None:
            return v, f"{row['ours']:.2f}", "floor", "set"
        if row["ours"] > rec:
            return v, f"{rec:.2f} -> {row['ours']:.2f}", "floor", "pass (floor raised)"
        return v, f"{rec:.2f}", "floor", ("pass" if row["ours"] >= rec else "FAIL")
    return v, "", "reference", ("FAIL" if v == "losing" else "pass")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--refs", required=True)
    ap.add_argument("--ours", required=True)
    ap.add_argument("--eval-root", default=os.environ.get("ONECONTACT_EVAL", os.path.expanduser("~/onecontact/eval/private")))
    ap.add_argument("--sets", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "sets.tsv"))
    ap.add_argument("--status", action="append")
    ap.add_argument("--tsv", required=True)
    ap.add_argument("--md")
    ap.add_argument("--resamples", type=int, default=1000)
    ap.add_argument("--seed", type=int, default=20261105)
    args = ap.parse_args()
    statuses = args.status or ["gating", "gating-hinted"]
    sets = [r for r in csv.reader(open(args.sets, encoding="utf-8"), delimiter="\t") if r and not r[0].startswith("#")][1:]
    rows = []

    def add(key, kind, cc, config, metric, mode, sstatus, res, accurate=None, note="", info=False):
        info_only = info or (kind == "name" and key == "u50r") or res["n"] < 10
        v, fnote, gate, status = floor_verdict(metric if kind == "name" else metric + (" hinted" if mode == "hinted" else ""), cc, res, info_only, kind)
        rows.append({"set": key, "kind": kind, "country": cc, "config": config, "metric": metric, "mode": mode, "set_status": sstatus,
                     "n": res["n"], "ours": res["ours"], "ours_ci": res["ours_ci"], "best_ref": res.get("best", ""), "best_score": res.get("best_score", ""),
                     "diff": res.get("diff", ""), "diff_ci": res.get("diff_ci", ""), "verdict": v, "gate": gate, "status": status, "floor": fnote,
                     "refs": res.get("all_refs", {}), "accurate_alone": accurate if accurate is not None else "", "note": note})

    for key, d, kind, cc, items, sha, sstatus, note in sets:
        if sstatus not in statuses:
            continue
        if kind not in ("address", "name"):
            continue  # extraction sets are scored by fresh-web.sh and extract-table.py
        o = os.path.join(args.ours, key, f"{kind}-{cc}")
        r = os.path.join(args.refs, key, f"{kind}-{cc}")
        if kind == "address":
            gold = score.load(os.path.join(args.eval_root, d, f"gold-address-{cc}.jsonl"))
            ids = sorted(gold)
            modes = [("hinted", "models-hint-address.jsonl", "accurate-hint-address.jsonl", ["libpostal", "libpostal-country-text", "senzing", "senzing-country-text"]),
                     ("no hint", "models-address.jsonl", "accurate-address.jsonl", ["libpostal", "senzing"])]
            if sstatus == "gating-hinted":
                modes = modes[:1]
            # The Tier 1 package is the address model of US and Canada: its rows are scored beside the `.Models` ones.
            for cfg, prefix in [("models", "models")] + ([("tier1", "tier1")] if cc in ("US", "CA") and os.path.exists(os.path.join(o, "tier1-address.jsonl")) else []):
                for mode, ours_f, acc_f, refnames in modes:
                    ours_f = ours_f.replace("models", prefix, 1)
                    systems = {"ours": load_opt(os.path.join(o, ours_f))}
                    acc = load_opt(os.path.join(o, acc_f))
                    if acc:
                        systems["accurate"] = acc
                    for rn in refnames:
                        systems[rn] = load_opt(os.path.join(r, rn + ".jsonl"))
                    per = {n: [score.address_item(gold[i], dd.get(i), False) for i in ids] for n, dd in systems.items() if dd}
                    full = {n: [(1 if t[3] else 0, 1) for t in v] for n, v in per.items()}
                    for metric, stat, data in (("address field F1", score.f1_stat, per), ("address full parse", score.ratio_stat, full)):
                        res = compare(data, stat, len(ids), "ours", refnames, args.seed, args.resamples)
                        accv = None
                        if "accurate" in data:
                            accv = round(100 * stat(data["accurate"]), 2)
                        add(key, kind, cc, cfg, metric, mode, sstatus, res, accv)
        else:
            gold = score.load(os.path.join(args.eval_root, d, f"gold-name-{cc}.jsonl"))
            ids = sorted(gold)
            cfgs = [("models", "models-name.jsonl")] + ([("tier1", "tier1-name.jsonl")] if cc in ("US", "CA") else [])
            refs = {n: load_opt(os.path.join(r, "names", n + ".jsonl")) for n in ("nameparser", "probablepeople", "cleanco", "nps")}
            systems = {n: dd for n, dd in refs.items() if dd}
            for cfg, f in cfgs:
                systems[cfg] = load_opt(os.path.join(o, f))
            acc = load_opt(os.path.join(o, "accurate-name.jsonl"))
            if acc:
                systems["accurate"] = acc
            tok, ctok, cls, det = {}, {}, {}, {}
            for n, dd in systems.items():
                tok[n], ctok[n], cls[n], det[n] = [], [], [], []
                has_class = any("class" in v for v in dd.values())
                for i in ids:
                    g = gold[i]
                    words = g["text"].split()
                    gl = g["labels"].split()
                    p = dd.get(i)
                    pl = score.assign(g["text"], p.get("parts", {})) if p else ["O"] * len(words)
                    right = sum(1 for a, b in zip(gl, pl) if a == b)
                    if g["class"] in ("person", "multiple"):
                        tok[n].append((right, len(words)))
                    elif g["class"] == "company":
                        ctok[n].append((right, len(words)))
                        goldL = [w for w, l in zip(words, gl) if l == "L"]
                        predL = [w for v in (p or {}).get("parts", {}).get("L", []) for w in str(v).split()]
                        has = bool(p["has_form"]) if p and "has_form" in p else bool(predL)
                        det[n].append((1 if has == bool(goldL) else 0, 1))
                    if has_class:
                        cls[n].append((1 if p and p.get("class") == g["class"] else 0, 1))
            for cfg, f in cfgs:
                # compare() names the system under test "ours"; map the configuration to it.
                for metric, data, refnames in (("person tokens", tok, ["nameparser", "probablepeople"]), ("company tokens", ctok, ["probablepeople"]),
                                               ("class", cls, ["probablepeople"]), ("legal form", det, ["cleanco"])):
                    sub = {n: v for n, v in data.items() if (n in refnames or n == cfg or n == "accurate") and v}
                    if cfg not in sub or not sub[cfg]:
                        continue
                    sub = {n: v for n, v in sub.items() if len(v) == len(sub[cfg])}
                    sub["ours"] = sub[cfg]
                    refn = [x for x in refnames if x in sub]
                    res = compare(sub, score.ratio_stat, len(sub[cfg]), "ours", refn, args.seed, args.resamples)
                    accv = round(100 * score.ratio_stat(sub["accurate"]), 2) if "accurate" in sub else None
                    add(key, kind, cc, cfg, metric, "", sstatus, res, accv)
                # Information only: NameParserSharp (a port of python-nameparser, run as a released package) on the same person items, when its predictions are present.
                if "nps" in tok and tok["nps"] and tok.get(cfg) and len(tok["nps"]) == len(tok[cfg]):
                    sub = {"ours": tok[cfg], "nps": tok["nps"]}
                    res = compare(sub, score.ratio_stat, len(tok[cfg]), "ours", ["nps"], args.seed, args.resamples)
                    add(key, kind, cc, cfg, "person tokens vs NameParserSharp", "", sstatus, res, None, info=True)

    cols = ["set", "kind", "country", "config", "metric", "mode", "set_status", "n", "ours", "ours_ci", "best_ref", "best_score", "diff", "diff_ci", "verdict", "gate", "status", "floor", "refs", "accurate_alone", "note"]
    with open(args.tsv, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, delimiter="\t")
        w.writerow(cols)
        for row in rows:
            w.writerow([json.dumps(row[c]) if isinstance(row[c], (list, dict)) else row[c] for c in cols])
    counts = {}
    for row in rows:
        counts[row["status"]] = counts.get(row["status"], 0) + 1
    print(len(rows), "rows", counts)


if __name__ == "__main__":
    main()
