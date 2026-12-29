"""Generate both editors' catalogs from the actual mod sources without a game installation."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest


class PhrasePlatforms(unittest.TestCase):
    def test_dungeon_run_messages(self):
        root = Path(__file__).resolve().parents[1]
        help_keys = ['ACCESSIBILITY_DUELS_CHOOSE_' + choice + '_HELP'
                     for choice in ('HERO_POWER', 'STARTER_TREASURE', 'TREASURE_REWARD', 'LOOT')]
        with tempfile.TemporaryDirectory() as temp:
            base = Path(temp) / 'ACCESSIBILITY.txt'
            catalog = Path(temp) / 'catalog.json'
            original = ('\ufeffTAG\tTEXT\r\nACCESSIBILITY_DUELS_CHOOSE_TYPE\tChoose a run\r\n'
                        'ACCESSIBILITY_SCREEN_TWIST_CRAFT_CARD\tCraft {0}\r\n'
                        'ACCESSIBILITY_BATTLEGROUNDS_DUOS_PING\tHearthstone Access\r\n')
            help_rows = ''.join(key + '\tChoisir {0}\r\n' for key in help_keys)
            base.write_bytes((original + help_rows).encode())
            subprocess.run([sys.executable, '-I', 'app/prepare-strings.py', base], cwd=root, check=True)
            expected = '\ufeffTAG\tTEXT\r\nACCESSIBILITY_BATTLEGROUNDS_DUOS_PING\tHearthstone Maccess\r\n'
            self.assertEqual(base.read_bytes(), (expected + help_rows).encode())
            subprocess.run([sys.executable, '-I', 'app/make-phrases-catalog.py', base, catalog],
                           cwd=root, check=True)
            rows = json.loads(catalog.read_text(encoding='utf-8'))
            self.assertEqual([row['k'] for row in rows if row['s'] == 'Adventures and solo modes'], help_keys)

    def test_platform_messages(self):
        root = Path(__file__).resolve().parents[1]
        with tempfile.TemporaryDirectory() as temp:
            base = Path(temp) / 'ACCESSIBILITY.txt'
            base.write_text('TAG\tTEXT\tCOMMENT\n', encoding='utf-8')
            messages = Path(temp) / 'messages.txt'
            catalog = Path(temp) / 'catalog.json'
            subprocess.run([sys.executable, '-I', 'app/make-rewrite-messages.py', base, messages, 'Mod', 'Core'],
                           cwd=root, check=True)
            for system in ('mac', 'windows'):
                with self.subTest(system=system):
                    subprocess.run([sys.executable, '-I', 'app/make-phrases-catalog.py', base, catalog, messages, system],
                                   cwd=root, check=True)
                    rows = {row['k']: row for row in json.loads(catalog.read_text(encoding='utf-8'))}
                    keys = rows.keys()
                    copied = rows['ACCESSIBILITY_REWRITE_MERCENARIES_PARTY_COPIED']
                    self.assertEqual(copied['o'], 'Your party has been copied!')
                    self.assertEqual(copied['s'], 'Mercenaries')
                    for message in ('TEXT_BOX_HELP_MAC', 'OPTIONS_SPEECH_VOICEOVER', 'OPTIONS_KEYS_WINDOWS', 'OPTIONS_OPEN_REPAIR'):
                        # The optional Windows keyboard layout is a Mac setting.
                        self.assertEqual('ACCESSIBILITY_REWRITE_' + message in keys, system == 'mac', message)
                    for message in ('TEXT_BOX_HELP_WINDOWS', 'SPEECH_WINDOWS_VOICE', 'OPTIONS_APP_NO_ADMIN', 'OPTIONS_OPEN_REPAIR_WINDOWS'):
                        self.assertEqual('ACCESSIBILITY_REWRITE_' + message in keys, system == 'windows', message)
                    self.assertIn('ACCESSIBILITY_REWRITE_TEXT_BOX_COPIED', keys)
                    for message in ('REPAIR', 'REPAIR_IN_MATCH', 'APP_MISSING_REPAIR'):
                        self.assertIn('ACCESSIBILITY_REWRITE_OPTIONS_' + message, keys)


if __name__ == '__main__':
    unittest.main()
