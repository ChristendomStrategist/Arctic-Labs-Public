#!/bin/bash
# Drive the standalone menu in a fake game without a network request, GUI or installation.
set -eu
src="$(cd "$(dirname "$0")/../app/src/main" && pwd)"
scratch="$(mktemp -d "${TMPDIR:-/tmp}/maccess-menu-test.XXXXXX")"
trap 'rm -rf "$scratch"' EXIT
export HOME="$scratch" ROOT="$scratch/game"
acc="$ROOT/Accessibility"
res="$scratch/download.app/Contents/Resources"
saved="$acc/Hearthstone Maccess.app/Contents/Resources/rewrite"
mkdir -p "$ROOT/Hearthstone.app" "$acc/mod" "$acc/HearthstoneAccess" "$res/rewrite" "$saved"
cp "$src/../update.sh" "$src/uninstall.sh" "$res/"
touch "$res/speak.sh"
printf '%s\n' 'TITLE="Hearthstone Maccess"' VERSION=37.2 UPDATE_REPO=fixture > "$res/app-info.sh"
echo current > "$acc/HearthstoneAccess/HearthstoneAccess.dll"
echo 37.2 > "$saved/VERSION"
echo hooks > "$saved/hooks.txt"
echo different > "$res/rewrite/HearthstoneAccess.dll"
sed -e 's|^HS="/Applications/Hearthstone"$|HS="$ROOT"|' -e '/^main "\$@"$/d' "$src/launch.sh" > "$res/test.sh"
grep -q '^HS="\$ROOT"$' "$res/test.sh"
! grep -q '^main "\$@"' "$res/test.sh" || exit 1
cat >> "$res/test.sh" <<'STUBS'
record() { echo "$*" >> "$ROOT/events"; }
log() { :; }
open_log() { LOG="$ROOT/log"; }
say() { :; }
open() { record "$@"; }
codesign() { return 0; }
pgrep() { return 1; }
action_phrases() { record editor; }
detect_original() { record unexpected; return 1; }
stop_helper() { record unexpected; }
release_get_app() { record unexpected; return 1; }
release_fetch() { RELEASE_VERSION=37.3; return 0; }
dialog() {
    case "$1" in
        "Remove "*) record "$2 / $3 / $4"; echo "$4" ;;
        "Replace installed"*) echo changed > "$LIVE_DLL"; echo Install ;;
        "The installed mod"*) record stale ;;
        *) echo OK ;;
    esac
}
choose() {
    echo "$2" >> "$ROOT/focus"
    shift 2
    printf '%s\n' "$@" > "$ROOT/items"
    n=$(wc -l < "$ROOT/focus" | tr -d ' ')
    case "$scenario:$n" in
        menu:1) echo "$ITEM_CHECK" ;;
        menu:2) echo "$ITEM_PHRASES" ;;
        menu:3) echo "$ITEM_DETAILS" ;;
        menu:4) echo "$ITEM_REMOVE" ;;
        repair:1) echo "$ITEM_REPAIR" ;;
        swap:1) echo "$ITEM_BUILD" ;;
        upgrade:1)
            for i in {1..100}; do [ -s "$MENU_WORK/result" ] && break; sleep 0.02; done
            [ -s "$MENU_WORK/result" ] || record unexpected
            echo "Hearthstone Maccess 37.5" > "$MOD_DIR/installed-from.txt"
            echo "$ITEM_DETAILS" ;;
        *) echo "$ITEM_QUIT" ;;
    esac
}
main
STUBS
run_case() {
    export scenario="$1"
    echo "Hearthstone Maccess 37.2" > "$acc/mod/installed-from.txt"
    echo current > "$saved/HearthstoneAccess.dll"
    : > "$ROOT/events"
    : > "$ROOT/focus"
    bash "$res/test.sh"
    grep -Fxq "Repair Hearthstone Maccess" "$ROOT/items"
    ! grep -q unexpected "$ROOT/events" || exit 1
}
# A historical tag can be the latest GitHub release even after the local rename.
(
    ACC="$acc"
    . "$res/update.sh"
    for tag in 37.2.1 37.2.2 37.2.3 37.2.4 37.3; do
        echo "Hearthstone Maccess $tag" > "$acc/mod/installed-from.txt"
        printf '{"tag_name":"v%s","html_url":"https://github.com/example/project/releases/tag/v%s"}' "$tag" "$tag" > "$scratch/release.json"
        parsed="$(release_parser_js | osascript -l JavaScript - "$scratch/release.json" 37.2)"
        case "$tag" in
            37.2.[1-3]) expected=same; number=37.2 ;;
            *) expected=newer; number="$tag" ;;
        esac
        [ "$(installed_number)" = "$number" ]
        [ "$(echo "$parsed" | head -1)" = "$expected" ]
    done
)
echo "PASS 37.2 release order"
touch "$acc/no-update-check"
run_case menu
grep -Fxq 'Install this build' "$ROOT/items"
diff -u - "$ROOT/focus" <<'FOCUS'
Repair Hearthstone Maccess
Check for updates
Change what the mod says
Installation details
Remove Hearthstone Maccess
FOCUS
grep -Fxq 'editor' "$ROOT/events"
grep -Fxq 'Uninstall and keep settings / Complete uninstall / Cancel' "$ROOT/events"
run_case repair
grep -Fq "Hearthstone Maccess.app --args update" "$ROOT/events"
rm "$acc/no-update-check"
run_case upgrade
! grep -Fxq 'Update Hearthstone Maccess' "$ROOT/items" || exit 1
run_case swap
grep -Fxq stale "$ROOT/events"
echo 'PASS installer focus, safe removal, build selection, repair and stale updates'
