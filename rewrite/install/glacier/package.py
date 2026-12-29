"""Stage Glacier's Mac launcher adapter and the shared uninstaller in a new directory."""
import argparse
from pathlib import Path
import re
import subprocess

HELPER = Path(__file__).resolve().parents[2] / "app/src/main/uninstall.sh"
GAME_DIR = 'if [ "${2:-}" = "--game-dir" ] && [ -n "${3:-}" ]; then HS="${3%/}"; fi'
DISPATCH = '''    remove) cmd_remove ;;
    *) echo "usage: hsa-mac.sh status | install | remove [--game-dir FOLDER]"; exit 2 ;;'''

# Never fall back to /Applications after a typo in a custom installation path.
ARGUMENTS = r'''usage() {
    echo "Not done: usage: hsa-mac.sh status | install | remove | remove-complete [--game-dir FOLDER]"
    exit 2
}
case "$#" in
    0|1) ;;
    3)
        [ "$2" = "--game-dir" ] || usage
        HS="${3%/}"
        case "$HS/" in
            *//*|*/../*|*/./*|*$'\n'*|*$'\r'*) usage ;;
            /*) ;;
            *) usage ;;
        esac
        [ -d "$HS" ] && [ ! "$HS" -ef / ] || usage
        ;;
    *) usage ;;
esac'''

REMOVE = r'''# Glacier must confirm remove-complete in its own UI. Both commands are unattended.
cmd_remove() {
    local mode="$1" reason
    require_closed || return 1
    REWRITE="$HERE"
    unset -f maccess_uninstall
    if [ -z "$REWRITE" ] || [ ! -f "$REWRITE/uninstall.sh" ] || [ -L "$REWRITE/uninstall.sh" ] ||
        ! . "$REWRITE/uninstall.sh" || ! declare -F maccess_uninstall >/dev/null; then
        echo "Not done: Glacier's uninstaller is missing or damaged. Check and repair files in Glacier."
        return 1
    fi
    progress "Removing Hearthstone Maccess."
    if ! reason="$(maccess_uninstall "$mode" 2>&1)"; then
        reason="${reason//$'\n'/ }"
        printf 'Not done: %s\n' "${reason:-Hearthstone Maccess could not be removed.}"
        return 1
    fi
    if [ "$mode" = complete ]; then
        echo "Done: Hearthstone Maccess and its saved settings have been removed."
    else
        echo "Done: Hearthstone Maccess has been removed. Your settings are kept."
    fi
}
'''


def replace_once(text, old, new):
    if text.count(old) != 1:
        raise ValueError("Unexpected Glacier script layout. Review its removal and command handling.")
    return text.replace(old, new)


def package(source, destination, helper=HELPER):
    script = source.read_text(encoding="utf-8")
    script = replace_once(script, GAME_DIR, ARGUMENTS)
    script = replace_once(script, DISPATCH, '''    remove) cmd_remove keep ;;
    remove-complete) cmd_remove complete ;;
    *) usage ;;''')
    start = script.index("\ncmd_remove() {\n") + 1
    end = script.index("\n}\n", start) + 3
    if not script.startswith("\ncmd_status() {\n", end) or script.count("\ncmd_remove() {\n") != 1:
        raise ValueError("Unexpected Glacier removal function. Review it before packaging.")
    script = script[:start] + REMOVE + script[end:]
    uninstaller = helper.read_bytes()
    if not re.search(rb"^maccess_uninstall\s*\(\s*\)", uninstaller, re.MULTILINE):
        raise ValueError("Missing shared Maccess uninstaller.")
    files = {"hsa-mac.sh": script.encode("utf-8"), "uninstall.sh": uninstaller}
    for contents in files.values():
        subprocess.run(["/bin/bash", "-n"], input=contents, check=True)
    destination.mkdir(mode=0o700)  # Never overwrite a kit or a previous package.
    for name, contents in files.items():
        path = destination / name
        with path.open("xb") as stream:
            stream.write(contents)
        path.chmod(0o755 if name == "hsa-mac.sh" else 0o644)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help="Glacier's unmodified hsa-mac.sh")
    parser.add_argument("destination", type=Path, help="new staging directory")
    args = parser.parse_args()
    try:
        package(args.source, args.destination)
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        parser.error(str(error))
