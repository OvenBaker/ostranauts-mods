#!/usr/bin/env python3
"""Prints the Ad Aspera settings reference as Markdown, read straight from the source,
and rewrites the block between the SETTINGS markers in AdAspera/README.md.
Run from the repository root after changing any setting:  python3 tools/settings_table.py"""
import re, pathlib
root = pathlib.Path(__file__).resolve().parent.parent
src = (root / "AdAspera" / "AdAspera.cs").read_text(encoding="utf-8")
pat = re.compile(r'(Num|Flag)\("(\w+)", "(\w+)", ([^,]+),(?: ([\d.]+)f, ([\d.]+)f,)?\s*"((?:[^"\\]|\\.)*)"\)')
out, section = [], None
for kind, sec, key, default, lo, hi, desc in pat.findall(src):
    if sec != section:
        section = sec
        out += ["", f"### [{sec}]", "", "| Setting | Standard | Range | What it does |", "|---|---|---|---|"]
    if kind == "Flag":
        std, rng = ("on" if default.strip() == "true" else "off"), "on / off"
    else:
        std, rng = default.strip().rstrip("f"), f"{lo} to {hi}"
    out.append(f"| `{key}` | {std} | {rng} | {desc} |")
key = re.search(r'Config\.Bind\("Tuning", "Key", KeyCode\.(\w+),\s*"([^"]*)"', src)
out += ["", "### [Tuning]", "", "| Setting | Standard | What it does |", "|---|---|---|", f"| `Key` | {key.group(1)} | {key.group(2)} |"]
block = "\n".join(out).strip() + "\n"
readme = root / "AdAspera" / "README.md"
text = readme.read_text(encoding="utf-8")
a, b = "<!-- SETTINGS:START -->", "<!-- SETTINGS:END -->"
if a in text and b in text:
    text = text[: text.index(a) + len(a)] + "\n" + block + text[text.index(b):]
    readme.write_text(text, encoding="utf-8")
print(block)
