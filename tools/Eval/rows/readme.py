#!/usr/bin/env python3
"""Writes the README's trained-model tables from rows.py's TSV: only the rows that hold (gating sets, no loss, floors met).

usage: readme.py --rows rows.tsv --out readme-rows.md
"""
import argparse
import csv
import json


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--rows", required=True)
    ap.add_argument("--out", required=True)
    args = ap.parse_args()
    rows = list(csv.DictReader(open(args.rows, encoding="utf-8"), delimiter="\t"))

    def ok(r):
        return r["status"] in ("pass", "pass (floor raised)", "set")

    addr = {}
    for r in rows:
        if r["kind"] == "address" and r["metric"] == "address field F1" and r["config"] == "models" and ok(r):
            addr.setdefault(r["country"], {})[r["mode"]] = r
    out = ["| Country | Items | Ours, country given | Best of libpostal 1.1.4 and Senzing 1.2.0 | Difference [95% CI] | Ours, no country | Difference [95% CI] |", "|---|---|---|---|---|---|---|"]

    def d(r):
        a = json.loads(r["diff_ci"])
        return f"{float(r['diff']):+.1f} [{a[0]:+.1f}, {a[1]:+.1f}]"

    for cc in sorted(addr):
        h, n = addr[cc].get("hinted"), addr[cc].get("no hint")
        if not h:
            continue
        out.append(f"| {cc} | {h['n']} | {float(h['ours']):.1f} | {float(h['best_score']):.1f} | {d(h)} | " + (f"{float(n['ours']):.1f} | {d(n)} |" if n else "not gated | |"))
    parts = ["\n".join(out)]
    names = {}
    for r in rows:
        if r["kind"] == "name" and r["gate"] != "info" and r["config"] == "models":
            names.setdefault(r["country"], {})[r["metric"]] = r
    out = ["| Country | Person tokens | Company tokens | Class | Legal form |", "|---|---|---|---|---|"]
    for cc in sorted(names):
        cells = []
        for m in ("person tokens", "company tokens", "class", "legal form"):
            r = names[cc].get(m)
            if not r or not ok(r):
                cells.append("")
            elif r["gate"] == "floor":
                cells.append(f"{float(r['ours']):.1f} (floor {r['floor'].split('-> ')[-1]})")
            else:
                cells.append(f"{float(r['ours']):.1f} ({r['best_ref'][:13]} {float(r['best_score']):.1f})")
        out.append(f"| {cc} | " + " | ".join(cells) + " |")
    parts.append("\n".join(out))
    open(args.out, "w", encoding="utf-8").write("\n\n".join(parts) + "\n")


if __name__ == "__main__":
    main()
