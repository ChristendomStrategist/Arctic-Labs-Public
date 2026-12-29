"""Exercise the generated command line against inert launch and removal functions."""
from pathlib import Path
import runpy
import subprocess
import tempfile
import unittest

package = runpy.run_path(str(Path(__file__).with_name("package.py")))["package"]
ADAPTER = r'''#!/bin/bash
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"
COMMAND="${1:-status}"
HS="/fixture/default"
if [ "${2:-}" = "--game-dir" ] && [ -n "${3:-}" ]; then HS="${3%/}"; fi
require_closed() { if [ -n "${BUSY:-}" ]; then echo "Not done: game running"; exit 1; fi; }
log() { echo "unexpected log" >> "$HOME/log"; }
progress() { echo "Progress: $*"; }
cmd_install() { echo "install $HS"; }
cmd_remove() {
    echo "old remove"
}

cmd_status() {
    echo "status $HS"
}
case "$COMMAND" in
    status) cmd_status ;;
    install) cmd_install ;;
    remove) cmd_remove ;;
    *) echo "usage: hsa-mac.sh status | install | remove [--game-dir FOLDER]"; exit 2 ;;
esac
'''
UNINSTALL = r'''maccess_uninstall() {
    printf '%s\n' "$1" "$HS" "$REWRITE" > "$HOME/invocation"
    if [ -n "${BLOCKED:-}" ]; then echo "Restore failed." >&2; return 1; fi
    return 0
}
'''


class GlacierCommands(unittest.TestCase):
    def setUp(self):
        root = tempfile.TemporaryDirectory()
        self.addCleanup(root.cleanup)
        self.home = Path(root.name).resolve()
        self.game = self.home / "Game with spaces"
        self.game.mkdir()
        self.source = self.home / "original.sh"
        self.source.write_text(ADAPTER)
        self.helper = self.home / "shared.sh"
        self.helper.write_text(UNINSTALL)
        self.kit = self.home / "staged files"
        self.invocation = self.home / "invocation"
        package(self.source, self.kit, self.helper)

    def command(self, *args, result=0, **env):
        p = subprocess.run([str(self.kit / "hsa-mac.sh"), *args], cwd=self.home,
                           env={"HOME": str(self.home), "PATH": "/bin:/usr/bin", **env},
                           stdin=subprocess.DEVNULL, capture_output=True, text=True, timeout=5)
        self.assertEqual(p.returncode, result, p.stdout + p.stderr)
        self.assertEqual(p.stderr, "")
        return p.stdout.strip().splitlines()[-1]

    def test_routes(self):
        self.assertEqual(self.command(), "status /fixture/default")
        self.assertEqual(self.command("install", "--game-dir", self.game), "install " + str(self.game))
        self.assertFalse(self.invocation.exists())
        self.assertIn("settings are kept", self.command("remove"))
        self.assertEqual(self.invocation.read_text().splitlines(), ["keep", "/fixture/default", str(self.kit)])
        self.assertTrue(self.command("remove-complete", "--game-dir", str(self.game) + "/").startswith("Done: "))
        self.assertEqual(self.invocation.read_text().splitlines(), ["complete", str(self.game), str(self.kit)])
        self.assertFalse((self.home / "log").exists())
        self.assertEqual(self.source.read_text(), ADAPTER)
        self.assertEqual((self.kit / "uninstall.sh").read_text(), UNINSTALL)

    def test_rejects_malformed_paths_and_arguments(self):
        for args in [("remove", "--purge"), ("remove-complete", "--game-dir"),
                     ("remove-complete", "--game-dir", self.game, "extra"), ("invalid",)]:
            self.assertTrue(self.command(*args, result=2).startswith("Not done:"))
        for path in ["", "/", "//", ".", "relative", str(self.game / ".."), str(self.home / "missing")]:
            self.command("remove-complete", "--game-dir", path, result=2)
        self.assertFalse(self.invocation.exists())

    def test_closed_game_and_failure_reporting(self):
        self.assertEqual(self.command("remove-complete", BUSY="yes", result=1), "Not done: game running")
        self.assertFalse(self.invocation.exists())
        self.assertEqual(self.command("remove", BLOCKED="yes", result=1), "Not done: Restore failed.")

    def test_missing_or_linked_helper(self):
        helper = self.kit / "uninstall.sh"
        helper.unlink()
        self.assertTrue(self.command("remove", result=1).startswith("Not done:"))
        helper.symlink_to(self.helper)
        self.assertTrue(self.command("remove-complete", result=1).startswith("Not done:"))
        self.assertFalse(self.invocation.exists())
        self.assertEqual(self.command("status"), "status /fixture/default")

    def test_shared_helper_after_the_game_was_removed(self):
        # The real cleanup runs only on fixtures. There is no game binary and
        # the shell functions below never touch launchd or the installed helper.
        sandbox = r'''ACC="$HS/Accessibility"
GAME_DLL="$HS/Hearthstone.app/Contents/Resources/Data/Managed/Assembly-CSharp.dll"
MOD_DIR="$ACC/mod"
BACKUP="$ACC/backup/Assembly-CSharp.original.dll"
STATUS="$ACC/.helper-status"
REQUEST="$ACC/.helper-request"
DISABLED="$ACC/.helper-disabled"
LABEL=fixture
AGENT="$HOME/Library/LaunchAgents/fixture.plist"
DOMAIN=test
HELPER_APP="$ACC/Hearthstone Access Helper.app"
launchctl() { echo "$*" >> "$HOME/calls"; return 1; }
install_helper() { exit 99; }
run_helper() { exit 99; }
'''
        self.source.write_text(ADAPTER.replace('HS="/fixture/default"', 'HS="$HOME/default"')
                               .replace("require_closed() {", sandbox + "require_closed() {"))
        self.kit = self.home / "packaged"
        package(self.source, self.kit)
        live = self.game / "Accessibility/HearthstoneAccess"
        live.mkdir(parents=True)
        settings = live / "classic-options.txt"
        settings.write_text("keep")
        (live / "HearthstoneAccess.dll").touch()
        (self.game / "Accessibility/other.txt").write_text("unrelated")
        for operation in ("remove", "remove-complete", "remove-complete"):
            self.assertTrue(self.command(operation, "--game-dir", self.game).startswith("Done:"))
            self.assertEqual(settings.exists(), operation == "remove")
            self.assertFalse((live / "HearthstoneAccess.dll").exists())
            self.assertTrue((self.game / "Accessibility/other.txt").exists())
        self.assertFalse(live.exists())
        self.assertFalse((self.home / "log").exists())
        self.assertTrue((self.home / "calls").exists())

    def test_refuses_to_overwrite_or_guess_changed_layout(self):
        with self.assertRaises(FileExistsError):
            package(self.source, self.kit, self.helper)
        self.source.write_text(ADAPTER.replace("cmd_status()", "new_status()"))
        with self.assertRaises(ValueError):
            package(self.source, self.home / "unexpected", self.helper)
        self.assertFalse((self.home / "unexpected").exists())


if __name__ == "__main__":
    unittest.main()
