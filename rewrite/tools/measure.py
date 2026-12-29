#!/usr/bin/env python3
# Does the mod read the screen anywhere it shouldn't? Every screen speaks from the game's data. Only the general readers
# (GENERAL_READERS: the popup reader for a popup nobody has written a reader for) read what's on the screen,
# whatever it is. Every build runs this and stops when a screen read turns up anywhere else.
#   Screen reads: places that read what the game draws (drawn text, text fields found by name, objects found in the
#   scene, scene paths, whether a button is on, pointer and screen positions).
#   Data reads: places that read the game's facts (entities and their tags, the game's managers, data models).
# Counted by matching code, with comments and strings left out. What's neither, but worth an eye, has lines of its own
# below the table: the game's own mouse in a match, fixed words of the game's layouts, the game's own buttons asked
# whether they're on.
# Usage: measure.py [rewrite folder] [--list] (the table, and each screen read outside the general readers with its
# file and line; --list: the general readers' too). Exit code 1 when there's one outside them.
import os, re, sys

ARGS = [a for a in sys.argv[1:] if a != '--list']
LIST = '--list' in sys.argv[1:]
ROOT = os.path.abspath(ARGS[0] if ARGS else os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
MOD = os.path.join(ROOT, 'Mod')

SCREEN = {
    # UberText.Text, TextMeshPro and Unity UI .text: what's drawn on the screen
    # (System.Text and the mod's own Core.Text are names, not reads)
    'drawn text': r'(?<!System)(?<!Core)\.(?:Text|text)\b(?!\s*\.(?:Get|Format)\b)',
    # A private text field read by name (.Field<UberText>("m_...")): the drawn text again, found by its field name
    'text field by name': r'\.Field<(?:UberText|TextMeshPro|TMP_Text|UnityEngine\.UI\.Text)>',
    'scene search': r'\bGetComponents?(?:InChildren|InParent)?\s*<|\bFind(?:Any|First)?Objects?(?:Of|By)Type\b|\bGameObject\.Find\(|\.Find(?:Child)?\("|\.GetChild\(|\bScenePath\(',
    'button state': r'\bactiveInHierarchy\b|\bactiveSelf\b|\bisActiveAndEnabled\b|\.isHidden\(\)|\.IsEnabled\(\)|\.enabled\b|\.interactable\b',
    # Moving the pointer or clicking at a place on the screen (Pointer.Click alone isn't a read: it's the mouse button)
    # (moving it in a match is counted apart: MATCH_POINTER)
    'pointer or screen position': r'\bPointer\.(?:Move\w*|SimulateClick\w*|ClickCenterOfScreen)\(|\bWorldToScreenPoint\(|\bScreenToWorldPoint\(|\bScreenPointToRay\(',
}
# The game's own mouse in a match. The game shows a card's keywords, targets and effects for what's under the mouse, the
# held card follows it, and a Battlegrounds move goes to the place it's over: the mod points it at the card the player
# is on, as a hand would. What's said never comes from it.
MATCH_FOLDERS = ('Match/', 'Battlegrounds/', 'Mercenaries/')
MATCH_POINTER = r'\bPointer\.Move\w*\('
POINTER_FILE = 'Match/Pointer.cs'
# Words that are part of the game's own layouts (a button's label, a banner's fixed text): the game keeps them nowhere
# else, and no data draws them. Counted on their own line, not as screen reads.
FIXED_LABEL = r'\.GetText\(\)|\bGameUi\.FixedText\('
# Whether the game has one of its own buttons on, where it keeps no other record of it: asked of the game, not read off
# the screen, so counted on its own line too.
BUTTON_ON = r'\bGameUi\.IsOn\('
# Another component of an object the mod was already given: no search, so on that line too.
SAME_OBJECT = r'\bGameUi\.Part<'
# A part of one of the game's layouts, by its place in it, to press what the game keeps nowhere else (what takes the
# click that closes a card): nothing that's said comes from it.
LAYOUT_PART = r'\bGameUi\.LayoutPart\('
# What's typed in the game's text box: its input field's own value, which the keys the mod adds there also change. Not
# what's drawn of it (a password's stars, the end of a long line).
TYPED_FILE = 'Ui/TextBoxKeys.cs'
TYPED = r'\bbox\.text\b'
# What's to play with on the game board (the things in its corners, the pets) is objects in the scene and nothing else:
# the game has no list of them. So finding them, asking whether they're there and where the mouse goes for them has a line
# of its own; words drawn on the screen would count there as anywhere.
BOARD_FILES = ('Match/BoardThings.cs', 'Match/PetPlay.cs', 'Match/PetToys.cs')
BOARD_KINDS = ('scene search', 'button state', 'pointer or screen position')
# Where those are made (Ui/GameUi.cs): their uses are what's counted
HELPERS = r'^\s*internal static [\w<>]+ (?:FixedText|IsOn|Part<T>|LayoutPart)\(.*$'
# A data model's own text, read in a line of its own: the game's data, not what's drawn of it
MODEL_TEXT = r'^[ \t]*internal static string TextOf\([A-Z]\w*DataModel (\w+)\) => \1\.Text;[ \t]*$'
DATA = {
    'tags': r'\b(?:GetTag|HasTag|GetRealTimeTag|GetTagValue)\(',
    'entities': r'\b(?:GetEntity|GetEntityDef|GetEntityByID|GetCardDef)\(|\.GetEntity\(\)',
    'managers': r'\b[A-Z][A-Za-z0-9]*(?:Mgr|Manager|Cache|State|Service|Director|Display|Tray)\.Get\(\)',
    'data models': r'\b[A-Z][A-Za-z0-9]*DataModel\b',
}
PRIVATE_FIELD = r'\.Field<'
SCENE_PATH = r'\.Find\(\$?@?"[^"]*/|\bScenePath\([^;]*?,\s*\$?@?"[^"]*/'
DATA_MODEL_NAME = r'\b([A-Z][A-Za-z0-9]*DataModel)\b'

# The readers that read whatever is on the screen: what's used when nothing knows the dialog or popup
GENERAL_READERS = ['Game/PopupContent.cs', 'Game/PopupWords.cs', 'Game/HitTest.cs', 'Screens/DialogScreen.cs',
                   'Screens/Popups/PopupWatch.cs']  # finds the popup nothing else reads, for the general reader


def under(*folders):
    return lambda p: p.startswith(tuple(f + '/' for f in folders))


# (area, test on the path relative to Mod/); the first match wins
AREAS = [
    ('General popup readers', lambda p: p in GENERAL_READERS),
    ('Popups', under('Screens/Popups')),
    ('Dialogs', under('Screens/Dialogs')),
    ('Main menu, play menus and options', under('Screens/MainMenu', 'Screens/Options')),
    ('Shop', under('Screens/Shop')),
    ('Collection', under('Screens/Collection')),
    ('Pack opening', under('Screens/Packs')),
    ('Friends list', under('Screens/Social')),
    ('Journal and rewards', under('Screens/Journal')),
    ('Tavern Brawl', under('Screens/Brawl')),
    ('Adventure', under('Screens/Adventure')),
    ('Arena', under('Screens/Arena')),
    ('End of game screens', under('Screens/EndOfGame')),
    ('Tutorial', under('Screens/Tutorial')),
    ('Matches', under('Match')),
    ('Battlegrounds', under('Battlegrounds')),
    ('Mercenaries', under('Mercenaries')),
    ("The simple screens (after a game update)", under('Screens', 'Game')),
    ('Hooks', under('Hooks')),
    ('The rest (engine, data, platform)', lambda p: True),
]


def strip(code):
    # Comments and string contents out (a string's text isn't a read); "..." kept as "" so .Find("a/b") still counts
    # a scene path: those are measured on the original text. What's between an interpolated string's braces is code
    # and stays. Line breaks stay, so a line is the same line.
    out, i, n = [], 0, len(code)
    while i < n:
        c = code[i]
        if code.startswith('//', i):
            j = code.find('\n', i)
            i = n if j < 0 else j
        elif code.startswith('/*', i):
            j = code.find('*/', i + 2)
            end = n if j < 0 else j + 2
            out.append('\n' * code.count('\n', i, end))
            i = end
        elif c == '"' or code.startswith('@"', i) or code.startswith('$"', i) or code.startswith('$@"', i) or code.startswith('@$"', i):
            verbatim = '@' in code[i:i + 3].split('"')[0]
            interpolated = '$' in code[i:i + 3].split('"')[0]
            j = code.index('"', i) + 1
            while j < n:
                if interpolated and code[j] == '{':
                    if j + 1 < n and code[j + 1] == '{':
                        j += 2
                        continue
                    end = closing_brace(code, j)
                    out.append('(' + strip(code[j + 1:end]) + ')')
                    j = end + 1
                    continue
                if code[j] == '\\' and not verbatim:
                    j += 2
                    continue
                if code[j] == '"':
                    if verbatim and j + 1 < n and code[j + 1] == '"':
                        j += 2
                        continue
                    break
                j += 1
            out.append('""' + '\n' * (code.count('\n', i, j) if verbatim else 0))
            i = j + 1
        elif c == "'" and i + 2 < n and (code[i + 2] == "'" or code[i + 1] == '\\'):
            j = code.find("'", i + 2 if code[i + 1] == '\\' else i + 1)
            out.append("' '")
            i = (n if j < 0 else j) + 1
        else:
            out.append(c)
            i += 1
    return re.sub(MODEL_TEXT, '', ''.join(out), flags=re.M)


def closing_brace(code, start):
    # The end of an interpolated string's {expression}, with the strings and braces inside it
    depth, j, n = 0, start, len(code)
    while j < n:
        c = code[j]
        if c == '"':
            j += 1
            while j < n and code[j] != '"':
                j += 2 if code[j] == '\\' else 1
        elif c == '{':
            depth += 1
        elif c == '}':
            depth -= 1
            if depth == 0:
                return j
        j += 1
    return n


def files():
    for root, dirs, fs in os.walk(MOD):
        dirs[:] = [d for d in dirs if d not in ('bin', 'obj')]
        for f in sorted(fs):
            if f.endswith('.cs'):
                path = os.path.join(root, f)
                yield os.path.relpath(path, MOD).replace(os.sep, '/'), open(path, encoding='utf-8', errors='ignore').read()


def screen_reads(rel, code, bare):
    # (line, kind) of each
    found = [(bare.count('\n', 0, m.start()) + 1, kind) for kind, pattern in SCREEN.items() for m in re.finditer(pattern, bare)]
    return sorted(found + [(code.count('\n', 0, m.start()) + 1, 'scene path') for m in re.finditer(SCENE_PATH, code)])


def main():
    rows = {name: {'lines': 0, 'screen': 0, 'data': 0} for name, _ in AREAS}
    general, misplaced, models = [], [], set()
    private_fields = match_pointer = fixed_labels = buttons_on = same_object = layout_parts = typed = board_objects = 0
    for rel, code in files():
        area = next(name for name, test in AREAS if test(rel))
        bare = strip(code)
        if rel == 'Ui/GameUi.cs':
            bare = re.sub(HELPERS, '', bare, flags=re.M)
        elif rel == TYPED_FILE:
            bare, typed = re.subn(TYPED, 'box', bare)
        elif rel.startswith(MATCH_FOLDERS):
            bare, n = re.subn(MATCH_POINTER, 'Aim(', bare)
            match_pointer += n
            if rel == POINTER_FILE:  # where a place in the game becomes a place for the mouse
                bare = re.sub(SCREEN['pointer or screen position'], 'Aim(', bare)
        row = rows[area]
        row['lines'] += code.count('\n')
        reads = screen_reads(rel, code, bare)
        if rel in BOARD_FILES:
            board_objects += sum(kind in BOARD_KINDS for _, kind in reads)
            reads = [(line, kind) for line, kind in reads if kind not in BOARD_KINDS]
        row['screen'] += len(reads)
        lines = code.split('\n')
        (general if rel in GENERAL_READERS else misplaced).extend(f'{rel}:{line}: {kind}: {lines[line - 1].strip()[:150]}' for line, kind in reads)
        for pattern in DATA.values():
            row['data'] += len(re.findall(pattern, bare))
        private_fields += len(re.findall(PRIVATE_FIELD, bare))
        if rel not in GENERAL_READERS:
            fixed_labels += len(re.findall(FIXED_LABEL, bare))
            buttons_on += len(re.findall(BUTTON_ON, bare))
            same_object += len(re.findall(SAME_OBJECT, bare))
            layout_parts += len(re.findall(LAYOUT_PART, bare))
        models.update(re.findall(DATA_MODEL_NAME, bare))

    print('Screen reads by area (tools/measure.py says what counts):')
    print(f"  {'Area':42} {'Lines':>7} {'Screen':>7} {'Data':>6}")
    total = {'lines': 0, 'screen': 0, 'data': 0}
    for name, _ in AREAS:
        r = rows[name]
        if r['lines'] == 0:
            continue
        for k in total:
            total[k] += r[k]
        print(f"  {name:42} {r['lines']:>7,} {r['screen']:>7,} {r['data']:>6,}")
    print(f"  {'Whole mod':42} {total['lines']:>7,} {total['screen']:>7,} {total['data']:>6,}")
    print(f"  Data: {private_fields} private fields read by name; {len(models)} of the game's data models read")
    print(f"  Not counted as screen reads: the game's own mouse moved in matches {match_pointer};"
          f" fixed words of the game's own layouts (button labels and the like) {fixed_labels};"
          f' the game asked whether one of its buttons is on {buttons_on};'
          f' another part of an object already given {same_object};'
          f' a part of a layout found to press it {layout_parts};'
          f" what's typed in the game's text box {typed};"
          f" the game board's own objects {board_objects}")
    if LIST:
        print("  The general readers':")
        for read in general:
            print('    ' + read)
    if misplaced:
        print(f'  SCREEN READS OUTSIDE THE GENERAL READERS ({len(misplaced)}): use the game\'s data instead (ARCHITECTURE.md)')
        for read in misplaced:
            print('    ' + read)
        sys.exit(1)
    print(f'  Screen reads outside the general readers: 0')


main()
