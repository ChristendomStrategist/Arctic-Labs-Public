#!/usr/bin/env python3
"""Compares the game names the code looks up by reflection with Mod/game-names.txt.

The list is what build.sh and the mod's self-test check against the game, so a name that's missing from it would break
unnoticed after a game update, and one that nothing uses any more would be reported for nothing. Only the member's name is
compared: the code doesn't say which type it's looked up on. Prints the differences; exits with 1 when a name the code uses
isn't listed.
"""
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
LOOKUPS = [
    r'\bField<(?:[^<>()]|<(?:[^<>()]|<[^<>()]*>)*>)*>\(\s*"([^"]+)"',
    r'\bField<(?:[^<>()]|<(?:[^<>()]|<[^<>()]*>)*>)*>\(\s*[^;"]*?\?\s*"([^"]+)"\s*:\s*"[^"]+"',
    r'\bField<(?:[^<>()]|<(?:[^<>()]|<[^<>()]*>)*>)*>\(\s*[^;"]*?\?\s*"[^"]+"\s*:\s*"([^"]+)"',
    r'\bProperty<(?:[^<>()]|<(?:[^<>()]|<[^<>()]*>)*>)*>\(\s*"([^"]+)"',
    r'\bSetField\(\s*"([^"]+)"',
    r'\bSetProperty\(\s*"([^"]+)"',
    r'\bStaticField<(?:[^<>()]|<[^<>()]*>)*>\(\s*[^;]*?,\s*"([^"]+)"',
    r'\bHasField\(\s*typeof\([^)]*\),\s*"([^"]+)"',
    r'\bReflect\.Call(?:Static)?\(\s*[^;"]*?,\s*"([^"]+)"',
    r'\bReflect\.Call(?:Static)?\(\s*[^;"]*?,\s*[^;"]*?\?\s*"([^"]+)"\s*:\s*"[^"]+"',
    r'\bReflect\.Call(?:Static)?\(\s*[^;"]*?,\s*[^;"]*?\?\s*"[^"]+"\s*:\s*"([^"]+)"',
    r'\bFindMethod\(\s*typeof\([^)]*\),\s*"([^"]+)"',
]
# Looked up on the game's collections and data models, which every version of the game has
COMMON = {'get_Item', 'ContainsKey', 'TryGetValue', 'Add', 'Clear', 'Remove', 'get_Count', 'get_Keys', 'get_Values'}


def strip_comments(text):
    return re.sub(r'^\s*//.*$', '', text, flags=re.M)


def main():
    listed = {}
    for line in (ROOT / 'Mod/game-names.txt').read_text(encoding='utf-8').split('\n'):
        line = line.strip()
        if line and not line.startswith('#'):
            member = re.sub(r'/\d+$', '', line).rsplit('.', 1)[-1]
            listed.setdefault(member, []).append(line)
    used, words = {}, set()
    for path in sorted((ROOT / 'Mod').rglob('*.cs')):
        if 'bin' in path.parts or 'obj' in path.parts:
            continue
        text = strip_comments(path.read_text(encoding='utf-8'))
        words.update(re.findall(r'"([A-Za-z_]\w*)"', text))
        for pattern in LOOKUPS:
            for match in re.finditer(pattern, text):
                used.setdefault(match.group(1), set()).add(str(path.relative_to(ROOT)))
    missing = {n: f for n, f in used.items() if n not in listed and n not in COMMON}
    stale = [line for member, lines in listed.items() if member not in words for line in lines]
    for name in sorted(missing):
        print(f'not on the list: {name} ({", ".join(sorted(missing[name]))})')
    for line in sorted(stale):
        print(f'nothing uses: {line}')
    print(f'{len(used)} names looked up, {len(missing)} not on the list, {len(stale)} listed ones nothing uses')
    return 1 if missing else 0


if __name__ == '__main__':
    sys.exit(main())
