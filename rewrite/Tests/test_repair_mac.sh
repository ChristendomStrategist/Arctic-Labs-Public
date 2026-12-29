#!/bin/bash
# Exercise the app's F3 command in a private test folder. Never start a game, GUI, installer or update check.
set -eu
src="$(cd "$(dirname "$0")/../app/src/main" && pwd)"
scratch="$(mktemp -d "${TMPDIR:-/tmp}/maccess-repair.XXXXXX")"
trap 'rm -rf "$scratch"' EXIT
export HOME="$scratch"
export ROOT="$scratch/Hearthstone"
acc="$ROOT/Accessibility"
res="$acc/Hearthstone Maccess.app/Contents/Resources"
kit="$res/rewrite"
game="$ROOT/Hearthstone.app/Contents/Resources/Data/Managed"
mkdir -p "$game" "$acc/mod" "$acc/HearthstoneAccess" "$kit/Strings/enUS"
touch "$game/Assembly-CSharp.dll" "$kit/hsa-rewrite.sh" "$kit/hsa-patcher" "$kit/hsa-patcher-x64"
for f in "$kit/hooks.txt" "$kit/Strings/enUS/ACCESSIBILITY.txt" "$res/helper.tar" "$kit/HearthstoneAccess.dll"; do
    echo fixture > "$f"
done
cp "$src/../update.sh" "$src/uninstall.sh" "$res/"
touch "$res/speak.sh"
cat > "$res/app-info.sh" <<'INFO'
TITLE="Hearthstone Maccess"
VERSION=37.2
MOD_SUM="$(md5 -q "$RES/rewrite/HearthstoneAccess.dll")"
INFO
# Keep the real dispatch, confirmation logic, readiness checks, quit marker and action_install.
# Stub any access to the system or game outside the fixture before calling main.
sed -e 's|^HS="/Applications/Hearthstone"$|HS="$ROOT"|' -e '/^main "\$@"$/d' "$src/launch.sh" > "$res/test.sh"
grep -q '^HS="\$ROOT"$' "$res/test.sh"
! grep -q '^main "\$@"' "$res/test.sh" || exit 1
cat >> "$res/test.sh" <<'STUBS'
record() { echo "$1" >> "$ROOT/events"; }
log() { :; }
open_log() { :; }
say() { :; }
open() { record focus; }
release_fetch() { record network; return 1; }
pkill() { record kill; return 1; }
problem() { record problem; }
dialog() {
    [ "$2" = Repair ] && [ "$3" = Cancel ] || record wrong-default
    record ask
    if [ "$case_name" = changed ]; then echo newer > "$MOD_DIR/installed-from.txt"; fi
    if [ "$case_name" = cancel ]; then echo Cancel; else echo Repair; fi
}
pgrep() { [ -f "$ROOT/running" ]; }
sleep() {
    if [ "$(cat "$QUIT_REQUEST" 2>/dev/null)" = repair ]; then
        record request
        rm -f "$QUIT_REQUEST"
        [ "$case_name" = timeout ] || rm -f "$ROOT/running"
        if [ "$case_name" = swapped ]; then echo newer > "$MOD_DIR/installed-from.txt"; fi
    fi
}
detect_original() { record check; }
install_mod() {
    [ ! -f "$ROOT/running" ] || record unsafe
    record install
    [ "$case_name" != failed ]
}
finished() { record finished; }
relaunch_game() { record restart; }
main repair-from-game
STUBS
check() {
    export case_name="$1"
    : > "$ROOT/events"
    touch "$ROOT/running"
    echo "Hearthstone Maccess 37.2" > "$acc/mod/installed-from.txt"
    cp "$kit/HearthstoneAccess.dll" "$acc/HearthstoneAccess/"
    case "$1" in
        stopped) rm -f "$ROOT/running" ;;
        outdated) echo "Hearthstone Maccess 37.3" > "$acc/mod/installed-from.txt" ;;
        different) echo mismatch > "$acc/HearthstoneAccess/HearthstoneAccess.dll" ;;
        busy) mkdir "$acc/.update-check-running" ;;
    esac
    /bin/bash "$res/test.sh"
    [ "$1" != busy ] || rmdir "$acc/.update-check-running"
    actual="$(paste -sd ' ' "$ROOT/events")"
    [ "$actual" = "$2" ] && [ ! -e "$acc/.quit-game-request" ] && [ ! -e "$acc/.update-check-running" ] ||
        { echo "FAIL $1 ($actual)"; exit 1; }
    echo "PASS $1"
}
check cancel 'ask focus'
check busy ''
check stopped ''
check outdated 'problem focus'
check different 'problem focus'
check changed 'ask problem focus'
check timeout 'ask request problem focus'
check swapped 'ask request problem'
check failed 'ask request check install'
check success 'ask request check install finished restart'
