#!/bin/bash
# No live launchd, game files, real HOME or AppleScript.
set -eu
src="$(cd "$(dirname "$0")/../app/src/main" && pwd)"
scratch="$(mktemp -d "${TMPDIR:-/tmp}/maccess-uninstall.XXXXXX")"
trap 'rm -rf "$scratch"' EXIT
res="$scratch/Installer.app/Contents/Resources"
mkdir -p "$res/rewrite"
cp "$src/uninstall.sh" "$src/../update.sh" "$res/"
touch "$res/speak.sh"
printf '%s\n' 'TITLE="Hearthstone Maccess"' VERSION=37.2 UPDATE_REPO=fixture > "$res/app-info.sh"
sed -e 's|^HS="/Applications/Hearthstone"$|HS="$ROOT"|' -e '/^main "\$@"$/d' "$src/launch.sh" > "$res/test.sh"
grep -q '^HS="\$ROOT"$' "$res/test.sh"
! grep -q '^main "\$@"' "$res/test.sh" || exit 1
cat > "$res/rewrite/hsa-patcher" <<'STUB'
#!/bin/bash
[ "$1" = inspect ] && [ -s "$2" ] || exit 1
head -1 "$2"
echo "mvid: $(tail -1 "$2")"
echo "md5: $(md5 -q "$2")"
STUB
chmod +x "$res/rewrite/hsa-patcher"
cp -p "$res/rewrite/hsa-patcher" "$res/rewrite/hsa-patcher-x64"
cat >> "$res/test.sh" <<'STUBS'
say() { :; }
begin_progress() { :; }
open() { exit 88; }
launchctl() {
    case "$1" in
        bootout)
            if [ "$scenario" = changed ]; then echo changed > "$GAME_DLL"; fi
            [ "$scenario" != stuck ] ;;
        print) [ "$scenario" = stuck ] ;;
        *) exit 89 ;;
    esac
}
pgrep() { [ "$scenario" = running ]; }
install_helper() { echo installer >> "$ROOT/actions"; }
run_helper() {
    [ "$1" = restore ] || exit 90
    touch "$DISABLED"
    case "$scenario" in
        failed) echo "restore-failed blocked"; return ;;
        timeout) echo restore > "$REQUEST"; return 1 ;;
        wrong) echo "restored not-modded"; return ;;
    esac
    cp "$BACKUP" "$GAME_DLL"
    if [ "$scenario" = paused ]; then echo disabled; else echo restored; fi
}
release_fetch() { sleep 0.6; log late; return 1; }
dialog() {
    echo "$*" >> "$ROOT/prompts"
    case "$1" in
        "Remove Hearthstone Maccess?"*)
            [ "$4" = Cancel ] || exit 91
            case "$scenario" in
                keep) echo "$2" ;;
                cancel) echo Cancel ;;
                swap) echo swapped > "$LIVE_DLL"; echo "$3" ;;
                *) echo "$3" ;;
            esac ;;
        "Permanently delete"*)
            [ "$3" = Cancel ] || exit 92
            if [ "$scenario" = decline ]; then echo Cancel; else echo "$2"; fi ;;
        "Hearthstone is running"*) echo Cancel ;;
        *) echo OK ;;
    esac
}
choose() {
    if [ -e "$ROOT/menu" ]; then echo "$ITEM_QUIT"; return; fi
    shift 2; printf '%s\n' "$@" > "$ROOT/menu"
    if [ "$scenario" = remains ]; then echo "$ITEM_REMAINS"; else echo "$ITEM_REMOVE"; fi
}
main
wait
STUBS

check_case() (
    export scenario="$1" ROOT="$scratch/$1/Game Folder" HOME="$scratch/$1/Home"
    game="$ROOT/Hearthstone.app/Contents/Resources/Data/Managed/Assembly-CSharp.dll"
    acc="$ROOT/Accessibility"; live="$acc/HearthstoneAccess"
    backup="$acc/backup/Assembly-CSharp.original.dll"
    mkdir -p "${game%/*}" "$HOME/Library/Logs" "$acc"
    printf 'clean\n123\n' > "$game"
    if [ "$1" = remains ]; then
        touch "$acc/macos-tips.txt"
        bash "$res/test.sh"
        grep -Fxq 'Remove remaining Maccess files' "$ROOT/menu"
        [ ! -e "$acc" ]
        [ ! -e "$HOME/Library/Logs/Hearthstone Maccess.log" ]
        echo "PASS $1"; exit 0
    fi
    archive="$acc/_to_delete/Hearthstone Maccess 37.2 before the audit"
    legacy="$acc/.app-update 41/Hearthstone Access"
    mkdir -p "$live/clean" "$acc/mod" "$acc/backup" "$acc/phrase-sets" "$archive/HearthstoneAccess" "$acc/.rewrite-staging" \
        "$legacy" "$live/Strings/enUS" "$ROOT/Strings/enUS" "$acc/Sounds"
    cp "$game" "$backup"; md5 -q "$backup" > "$backup.md5"
    printf 'rewrite\n123\n' > "$game"; cp "$game" "$acc/mod/Assembly-CSharp.dll"
    echo installed > "$live/HearthstoneAccess.dll"
    touch "$live/clean/0123456789abcdef0123456789abcdef.dll" "$live/clean/user.dll" "$acc/.rewrite-staging/hsa-rewrite.sh" \
        "$live/Unrelated.dll" "$live/verbose-log.txt" \
        "$live/classic-options.txt" "$live/HearthstoneAccess.log" "$acc/macos-voice-volume.txt" "$acc/glacier.txt" \
        "$acc/no-update-check" "$acc/phrase-sets/My wording.txt" "$archive/HearthstoneAccess/HearthstoneAccess.dll" \
        "$archive/notes.txt" "$legacy/README.txt" "$acc/.app-update 41/hs372.tar" "$acc/phrase-sets/other.txt" \
        "$acc/mod/Other.txt" "$acc/Sounds/Custom.wav" "$acc/other.txt"
    echo '# Set: My wording' > "$acc/phrase-sets/My wording.txt"
    cp "$backup" "$live/clean/$(md5 -q "$backup").dll"
    echo original > "$live/Strings/enUS/ACCESSIBILITY.txt"
    echo edited > "$ROOT/Strings/enUS/ACCESSIBILITY.txt"
    echo safe > "$ROOT/untouched"
    ln -s "$ROOT/untouched" "$acc/macos-speech.txt"
    case "$1" in
        busy) mkdir "$live/.updating" ;;
        mismatch) printf 'clean\n999\n' > "$backup"; md5 -q "$backup" > "$backup.md5" ;;
        missing) rm "$backup" ;;
        linked) ln -s "$ROOT/untouched" "$acc/.update-repo" ;;
        corrupt) echo junk > "$backup.md5" ;;
        unknown) echo unknown > "$game" ;;
        clean) cp "$backup" "$game" ;;
        complete) cp "$live/Strings/enUS/ACCESSIBILITY.txt" "$ROOT/Strings/enUS/ACCESSIBILITY.txt" ;;
    esac
    bash "$res/test.sh"
    grep -Fxq safe "$ROOT/untouched"
    [ -f "$live/clean/0123456789abcdef0123456789abcdef.dll" ]
    for f in "$live/Unrelated.dll" "$live/clean/user.dll" "$archive/notes.txt" "$acc/.app-update 41/hs372.tar" "$acc/mod/Other.txt" "$acc/Sounds/Custom.wav" "$acc/other.txt" "$acc/phrase-sets/other.txt"; do
        [ -f "$f" ]
    done
    if [ "$1" != complete ]; then grep -Fxq edited "$ROOT/Strings/enUS/ACCESSIBILITY.txt"; fi
    case "$1" in
        complete|paused|clean|keep)
            grep -Fxq clean "$game"
            [ ! -f "$live/HearthstoneAccess.dll" ] && [ ! -f "$acc/glacier.txt" ] || exit 1
            if [ "$1" = keep ]; then
                [ -f "$live/classic-options.txt" ] && [ -f "$backup" ] && [ -f "$acc/phrase-sets/My wording.txt" ] || exit 1
            else
                for f in "$live/classic-options.txt" "$backup" "$acc/phrase-sets/My wording.txt" "$archive/HearthstoneAccess/HearthstoneAccess.dll" \
                    "$acc/macos-voice-volume.txt" "$acc/no-update-check" "$live/clean/$(md5 -q "$game").dll" "$acc/.rewrite-staging" \
                    "$acc/.app-update 41/Hearthstone Access" "$HOME/Library/Logs/Hearthstone Maccess.log"; do [ ! -e "$f" ]; done
            fi
            if [ "$1" = complete ]; then [ ! -e "$ROOT/Strings/enUS/ACCESSIBILITY.txt" ]; fi ;;
        *)
            [ -f "$live/HearthstoneAccess.dll" ] && [ -f "$live/classic-options.txt" ] || exit 1
            if [ "$1" != missing ]; then [ -f "$backup" ]; fi
            [ ! -e "$acc/.helper-request" ]
            case "$1" in failed|wrong|timeout|changed|stuck) ;; *) [ ! -e "$ROOT/actions" ] ;; esac ;;
    esac
    echo "PASS $1"
)
for name in keep complete cancel decline running swap busy mismatch missing corrupt linked unknown wrong failed timeout paused changed stuck clean remains; do
    check_case "$name"
done
