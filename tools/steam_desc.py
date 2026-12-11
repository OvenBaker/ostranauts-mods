#!/usr/bin/env python3
"""Steam version of a mod's description.

mod_info.json keeps the description as plain text with dash bullets, because the
game's own MODS screen shows it as typed. Steam has no markdown: lists are
[list] / [*] tags. This prints the description with each run of dash lines
turned into a Steam list. Usage: tools/steam_desc.py <Mod>
"""
import json, sys

def steam(text):
    out, inlist = [], False
    for line in text.split('\n'):
        if line.startswith('- '):
            if not inlist:
                out.append('[list]'); inlist = True
            out.append('[*]' + line[2:])
        else:
            if inlist:
                out.append('[/list]'); inlist = False
            out.append(line)
    if inlist:
        out.append('[/list]')
    return '\n'.join(out)

if __name__ == '__main__':
    d = json.load(open(sys.argv[1] + '/workshop/mod_info.json', encoding='utf-8-sig'))
    d = d[0] if isinstance(d, list) else d
    print(steam(d['strNotes']))
