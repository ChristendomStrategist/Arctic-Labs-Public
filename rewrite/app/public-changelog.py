#!/usr/bin/env python3
"""Format changelog.md for the app. Give the unreleased changes a version title
or omit that section when it is empty.

usage: public-changelog.py CHANGELOG.md TITLE OUT"""
import sys

src, title, out = sys.argv[1:4]
lines = open(src, encoding="utf-8").read().splitlines()
headings = [i for i, l in enumerate(lines) if l.startswith("## ")]
if not lines[headings[0]].startswith("## Unreleased"):
    sys.exit("public-changelog: changelog.md's first section isn't Unreleased")
if any(l.strip() for l in lines[headings[0] + 1:headings[1]]):
    lines = ["## " + title] + lines[headings[0] + 1:]
else:
    lines = lines[headings[1]:]

# Group into entries: a bullet with its indented continuation lines (joined) and the bullets under it (on their own lines)
result, entry = [], []
def flush():
    global entry
    if entry:
        text = entry[0]
        for l in entry[1:]:
            text += "\n" + l if l.lstrip().startswith("- ") else " " + l.strip()
        result.append(text)
    entry = []
for l in lines:
    if l.startswith("- "):
        flush(); entry = [l]
    elif l.startswith("  ") and entry:
        entry.append(l)
    else:
        flush()
        if l.startswith("Rewrite preview"):
            continue
        result.append(l)
flush()
open(out, "w", encoding="utf-8").write("\n".join(result) + "\n")
