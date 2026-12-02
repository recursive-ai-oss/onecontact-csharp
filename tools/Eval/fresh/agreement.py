#!/usr/bin/env python3
"""Prints how often the rules' own hinted reading of an address item equals its gold fields, as aggregate counts.

usage: agreement.py <gold-address.jsonl> <rules-prediction.jsonl>

An item agrees when every gold field has the same letters and digits (case folded, punctuation and spaces ignored) in the rules' reading and
the rules read no further field. Sets labelled over a second, layout-based pre-label (the British Isles drafts) record agreement with that
pre-label inside the gold file; this tool gives the figure against the rules, which is the one to quote.
"""
import json
import re
import sys


def fold(s):
    return re.sub(r"[\W_]+", "", s.lower())


gold = [json.loads(l) for l in open(sys.argv[1], encoding="utf-8") if l.strip()]
pred = {}
for l in open(sys.argv[2], encoding="utf-8"):
    if l.strip():
        r = json.loads(l)
        pred[r["id"]] = r
same = 0
for g in gold:
    p = pred.get(g["id"], {}).get("fields", {})
    a = {k: fold(v) for k, v in g["fields"].items() if fold(v)}
    b = {k: fold(v) for k, v in p.items() if fold(v)}
    same += a == b
print(f"items {len(gold)}, equal to the rules' reading {same} ({100 * same / max(1, len(gold)):.0f}%)")
