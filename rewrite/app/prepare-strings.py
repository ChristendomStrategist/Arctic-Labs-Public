"""Prepare the package copies of ACCESSIBILITY.txt before building either editor."""
from codecs import BOM_UTF8
from pathlib import Path
import sys

# Both editors also discover messages in the installed text. Keep the original
# Dungeon Run help IDs so translations and players' saved phrases still work.
RETIRED = {
    b'ACCESSIBILITY_DUELS_READ_STATS',
    b'ACCESSIBILITY_DUELS_CHOOSE_TYPE',
    b'ACCESSIBILITY_DUELS_LOSSES_COUNT',
    b'ACCESSIBILITY_DUELS_HEROIC_RUN_ENDED',
    b'ACCESSIBILITY_SCREEN_TWIST_CARDS_IN_DECK',
    b'ACCESSIBILITY_SCREEN_TWIST_HEROIC_DECK_LOCKED',
    b'ACCESSIBILITY_SCREEN_TWIST_CRAFT_CARD',
    b'ACCESSIBILITY_SCREEN_TWIST_PASSIVE_ABILITY',
}

for filename in sys.argv[1:]:
    path = Path(filename)
    data = path.read_bytes()
    prefix = BOM_UTF8 if data.startswith(BOM_UTF8) else b''
    lines = data[len(prefix):].splitlines(keepends=True)
    kept = (line for line in lines if line.partition(b'\t')[0].rstrip(b'\r\n') not in RETIRED)
    path.write_bytes(prefix + b''.join(kept).replace(b'Hearthstone Access', b'Hearthstone Maccess'))
