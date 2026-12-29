#!/bin/bash
# Hearthstone Maccess's installer. (Up to 0.4.1 the mod was called the Hearthstone Access rewrite. This script, the
# folder Accessibility/HearthstoneAccess and the files in it keep those names: older versions of the app and its helper
# look for them.)
#
#   hsa-rewrite.sh status       what's installed now
#   hsa-rewrite.sh install      install (or update) the mod
#   hsa-rewrite.sh clean        put the original game file back (no mod at all)
#   hsa-rewrite.sh prepare      (run by the Hearthstone Maccess app) like install, but leaves the game file itself to the
#                               app's background helper, which has macOS's permission to change Hearthstone.app
#   hsa-rewrite.sh update-game  (run by the background helper) prepare the mod for a new version of Hearthstone
#
# How the mod stays in the game: Battle.net puts the original game file back when you press Play, and the helper then
# copies what's in Accessibility/mod into the game. So this script puts the mod's game file there.
#
# After a Hearthstone update the game file is one the helper doesn't know. It runs update-game then (from the copy of
# this script kept in Accessibility/HearthstoneAccess), which makes the mod's game file from the new clean file, with
# every check install does. A hook that no longer matches the new game is left out and listed (update-report.txt); the
# mod turns off just the feature that needed it.
#
# Safety: Hearthstone must be closed (except for update-game, see there). The game file is only ever made from a CLEAN
# game file (never from a modded one), chosen by its identity, and only when exactly one clean file matches. The patched
# file is checked before it goes in, the game file is replaced in one step, and the result is checked again.

set -u
HS="${HSA_GAME_DIR:-/Applications/Hearthstone}"
ACC="$HS/Accessibility"
GAME="$HS/Hearthstone.app/Contents/Resources/Data/Managed/Assembly-CSharp.dll"
MANAGED="$(dirname "$GAME")"
MODDIR="$ACC/HearthstoneAccess"
CLEANDIR="$MODDIR/clean"
STAGE="$MODDIR/staging"
HELPER_MOD="$ACC/mod"
HERE="$(cd "$(dirname "$0")" && pwd)"
PATCHER="$HERE/hsa-patcher"
# Intel Macs use hsa-patcher-x64 (an Apple silicon Mac can run either; older kits have only hsa-patcher)
if [ "$(uname -m)" = "x86_64" ] && [ -f "$HERE/hsa-patcher-x64" ]; then
    PATCHER="$HERE/hsa-patcher-x64"
fi
LOG="$MODDIR/install.log"

export HSA_MANAGED="$MANAGED"

log() { mkdir -p "$MODDIR" && echo "$(date '+%Y-%m-%d %H:%M:%S') $*" >> "$LOG"; }
# Keep the install log small: past 1 MB it becomes install.log.1 (one previous file kept)
[ -f "$LOG" ] && [ "$(stat -f %z "$LOG" 2>/dev/null || echo 0)" -gt 1048576 ] && mv -f "$LOG" "$LOG.1" 2>/dev/null
fail() { echo "Not done: $*"; log "FAILED: $*"; exit 1; }

version() { cat "$HERE/VERSION" 2>/dev/null; }

# Which patcher this is: a checksum of its source code, written by the build (the program comes out a little different
# from every build, even with the same code); the program's own checksum when there's none
patcher_id() {
    local f="$HERE/patcher-id.txt"
    [ -f "$f" ] || f="$MODDIR/patcher-id.txt"
    if [ -f "$f" ]; then echo "source-$(tr -d '[:space:]' < "$f")"; else md5 -q "$PATCHER"; fi
}
kind_of() { "$PATCHER" inspect "$1" 2>/dev/null | head -1; }
# The first line and MVID come from one inspection, even when trying several backups.
inspection_mvid() { printf '%s\n' "$1" | sed -n 's/^mvid: //p'; }

require_closed() {
    # Tests run against a fake game folder (HSA_GAME_DIR) while the real game may be open
    if [ -n "${HSA_GAME_DIR:-}" ] && [ -n "${HSA_TEST_IGNORE_RUNNING:-}" ]; then
        return 0
    fi
    if pgrep -x Hearthstone >/dev/null 2>&1; then
        fail "Hearthstone is running. Quit Hearthstone (Command Q) and run this again."
    fi
}

require_tools() {
    [ -x "$PATCHER" ] || fail "hsa-patcher is missing next to this script ($PATCHER)."
    [ -s "$HERE/hooks.txt" ] || fail "The hook list is missing or empty."
    [ -f "$GAME" ] || fail "Hearthstone isn't in $HS."
    [ -f "$HERE/HearthstoneAccess.dll" ] || fail "HearthstoneAccess.dll is missing next to this script."
}

# Replaces a file in one step: a copy next to it, then a rename
replace_file() {
    local tmp="$2.hsa-new.$$"
    cp -f "$1" "$tmp" && mv -f "$tmp" "$2" && return 0
    rm -f "$tmp"
    return 1
}

# Right before the game file is replaced: it must still be the file this run started from (Battle.net may have updated
# or repaired it meanwhile). The player's own commands also check again that Hearthstone is closed; the helper's
# update-game doesn't wait for that (UPDATING_GAME, see cmd_update_game).
require_original_target() {
    [ -n "${UPDATING_GAME:-}" ] || require_closed
    [ -n "$1" ] && [ "$(md5 -q "$GAME" 2>/dev/null)" = "$1" ] ||
        fail "the game file changed while preparing the mod. Wait for Battle.net to finish and try again."
}

replace_game() {
    local tmp="$GAME.hsa-new.$$"
    cp -f "$1" "$tmp" || fail "couldn't stage a file inside Hearthstone.app."
    if ! (require_original_target "$2"); then
        rm -f "$tmp"
        exit 1
    fi
    mv -f "$tmp" "$GAME" || { rm -f "$tmp"; fail "couldn't change Hearthstone.app."; }
}

# One at a time: the helper's update-game and an install by the app make their files in the same staging
# folder. WAIT is how many seconds to wait for the other one. Exit code 3 when it's still running then: the helper leaves
# the game to the other one.
take_update_lock() {
    local waited=0 owner
    UPDATE_LOCK="$MODDIR/.updating"
    # (a folder that can't be changed: the steps after this one say so)
    mkdir -p "$MODDIR" 2>/dev/null && [ -w "$MODDIR" ] || return 0
    until mkdir "$UPDATE_LOCK" 2>/dev/null; do
        # Left over from an update that was stopped (the Mac slept or shut down): its process is gone, or it's older than
        # 10 minutes. Without this check it would block every update after it.
        owner="$(cat "$UPDATE_LOCK/pid" 2>/dev/null)"
        if { [ -n "$owner" ] && ! kill -0 "$owner" 2>/dev/null; } || [ -n "$(find "$UPDATE_LOCK" -maxdepth 0 -mmin +10 2>/dev/null)" ]; then
            rm -rf "$UPDATE_LOCK" 2>/dev/null && log "removed a stale update lock" && continue
        fi
        if [ "$waited" -ge "$1" ]; then
            echo "Not done: another update is running. Try again in a minute."
            log "another update is running"
            exit 3
        fi
        sleep 1
        waited=$((waited + 1))
    done
    echo $$ > "$UPDATE_LOCK/pid"
    trap 'rm -rf "$UPDATE_LOCK"' EXIT
}

# Keeps every clean game file we've seen, named by checksum, so each game build has its backup
remember_clean() {
    local file="$1" sum="$2" dest tmp
    dest="$CLEANDIR/$sum.dll"
    [ -n "$sum" ] && mkdir -p "$CLEANDIR" || return 1
    if [ "$(md5 -q "$dest" 2>/dev/null)" != "$sum" ]; then
        tmp="$dest.hsa-new.$$"
        if ! { cp -f "$file" "$tmp" && [ "$(md5 -q "$tmp")" = "$sum" ] && mv -f "$tmp" "$dest"; }; then
            rm -f "$tmp"
            return 1
        fi
        log "saved clean game file $sum"
    fi
}

# The clean game file for the build that's installed now. Prints its path, or nothing.
find_clean() {
    local info current_kind current_mvid candidates=() matches=() f sum
    # Quick (14 December 2026: about 4 seconds of reading the game file over and over): the game file is the one this
    # installer prepared last, and the clean file it was made from (patched-from.txt) is still kept
    local made
    made="$(sed -n 's/^clean //p' "$HELPER_MOD/patched-from.txt" 2>/dev/null)"
    if [ -n "$made" ] && [ -f "$HELPER_MOD/Assembly-CSharp.dll.md5" ] &&
        [ "$(md5 -q "$GAME" 2>/dev/null)" = "$(tr -d '[:space:]' < "$HELPER_MOD/Assembly-CSharp.dll.md5")" ]; then
        for f in "$ACC/backup/Assembly-CSharp.original.dll" "$CLEANDIR/$made.dll"; do
            if [ -f "$f" ] && [ "$(md5 -q "$f")" = "$made" ]; then
                echo "$f"
                return
            fi
        done
    fi
    info="$("$PATCHER" inspect "$GAME" 2>/dev/null)"
    current_kind="${info%%$'\n'*}"
    if [ "$current_kind" = "clean" ]; then
        sum="$(md5 -q "$GAME")"
        remember_clean "$GAME" "$sum" && echo "$CLEANDIR/$sum.dll"
        return
    fi
    [ -f "$ACC/backup/Assembly-CSharp.original.dll" ] && candidates+=("$ACC/backup/Assembly-CSharp.original.dll")
    for f in "$CLEANDIR"/*.dll; do [ -f "$f" ] && candidates+=("$f"); done
    if [ "$current_kind" = "rewrite" ]; then
        # A patched file keeps the identity (MVID) of the clean file it was made from
        current_mvid="$(inspection_mvid "$info")"
        [ -n "$current_mvid" ] || return 1
        # (the +"..." form: macOS's bash 3.2 stops at an empty list under set -u)
        for f in "${candidates[@]+"${candidates[@]}"}"; do
            info="$("$PATCHER" inspect "$f" 2>/dev/null)"
            [ "${info%%$'\n'*}" = "clean" ] && [ "$(inspection_mvid "$info")" = "$current_mvid" ] && matches+=("$f")
        done
    elif [ "$current_kind" = "hsa" ]; then
        # Build 54 was made for the game file its helper keeps as "the original"
        f="$ACC/backup/Assembly-CSharp.original.dll"
        [ -f "$f" ] && [ "$(kind_of "$f")" = "clean" ] && matches+=("$f")
    fi
    # The same file may be listed twice (backup and saved copy): count distinct checksums
    local sums
    sums="$(for f in "${matches[@]+"${matches[@]}"}"; do md5 -q "$f"; done | sort -u)"
    if [ "$(echo "$sums" | grep -c .)" = "1" ]; then
        echo "${matches[0]}"
    elif [ "$current_kind" = "rewrite" ] && [ -f "$ACC/backup/Assembly-CSharp.original.dll" ]; then
        # Battle.net can put back the same game build packaged differently (1 December 2026, Hearthstone 37.2: two
        # clean files with one identity, which patched to the same file). The backup is the newest one seen.
        for f in "${matches[@]+"${matches[@]}"}"; do
            if [ "$f" = "$ACC/backup/Assembly-CSharp.original.dll" ]; then
                echo "$f"
                return
            fi
        done
    fi
}

add_previous_mod() {
    local sum="$1"
    [ -n "$sum" ] || return 0
    touch "$HELPER_MOD/previous-mods.txt"
    grep -qx "$sum" "$HELPER_MOD/previous-mods.txt" || echo "$sum" >> "$HELPER_MOD/previous-mods.txt"
}

# Build from the clean game file and this kit's hooks, then verify the generated code.
# SKIP is 1 to leave out hooks that don't match this version of the game (patch.out lists them) instead of refusing it.
make_game_file() {
    local clean="$1" skip="$2" made="$STAGE/Assembly-CSharp.dll" result
    rm -f "$made"
    HSA_SKIP_UNMATCHED="$skip" "$PATCHER" patch "$clean" "$made" "$HERE/hooks.txt" > "$STAGE/patch.out" 2>&1
    result=$?
    cat "$STAGE/patch.out" >> "$LOG"
    [ "$result" = 0 ] || fail "the game file couldn't be prepared (see $LOG). Nothing was changed."
    "$PATCHER" verify "$made" >> "$LOG" 2>&1 || fail "the prepared game file didn't pass its check. Nothing was changed."
    "$PATCHER" ilcheck "$made" "$clean" "$MANAGED" >> "$LOG" 2>&1 || fail "the prepared game file failed the code check (see $LOG). Nothing was changed."
}

skipped_hooks() { grep -c '^skipped: ' "$STAGE/patch.out" 2>/dev/null; }

# What the game file in $STAGE is made from: the clean game file CLEAN, the hooks and the patcher
patch_record() { printf 'clean %s\ninputs %s %s\n' "$(md5 -q "$1")" "$(md5 -q "$HERE/hooks.txt")" "$(patcher_id)"; }

# The clean game file CLEAN is "the original" for the helper from now on: Battle.net puts it back, and the helper answers
# with the mod's copy in $HELPER_MOD. So it only changes after that copy, never before: an update that failed or stopped
# in between left the new Hearthstone's file as the original next to a mod file still made for the old Hearthstone, and
# the helper would have put that one into the new game (25 December 2026).
keep_original() {
    local clean="$1" backup="$ACC/backup/Assembly-CSharp.original.dll" sum old
    sum="$(md5 -q "$clean")" && mkdir -p "$ACC/backup" || return 1
    old="$(md5 -q "$backup" 2>/dev/null)"
    if [ "$old" != "$sum" ]; then
        # The one before it stays in $CLEANDIR
        [ -z "$old" ] || remember_clean "$backup" "$old" || return 1
        replace_file "$clean" "$backup" || return 1
    fi
    printf '%s\n' "$sum" > "$backup.md5"
}

# Puts the game file made in $STAGE from CLEAN into Accessibility/mod (where the helper installs from) and into the game.
# EXPECTED is the checksum of the game file this run started from.
put_in_place() {
    local file="$STAGE/Assembly-CSharp.dll" expected="$1" clean="$2" label sum old
    label="Hearthstone Maccess $(version)"
    # (prepare leaves the game file to the helper, which checks it itself)
    [ -n "${HSA_PREPARE_ONLY:-}" ] || require_original_target "$expected"
    sum="$(md5 -q "$file")"
    mkdir -p "$HELPER_MOD"
    old="$( [ -f "$HELPER_MOD/Assembly-CSharp.dll" ] && md5 -q "$HELPER_MOD/Assembly-CSharp.dll" )"
    [ -n "$old" ] && [ "$old" != "$sum" ] && add_previous_mod "$old"
    rm -f "$HELPER_MOD/patched-from.txt" "$HELPER_MOD/patched-from.out"
    replace_file "$file" "$HELPER_MOD/Assembly-CSharp.dll" || fail "couldn't write $HELPER_MOD."
    # The second line is for copies of the app from before the new name (up to Rewrite 0.4.1): they look for "Rewrite" and
    # its number, and without it one opened from an old download would offer to put its own version back
    printf '%s\nRewrite %s\n' "$label" "$(version)" > "$HELPER_MOD/installed-from.txt"
    echo "$sum" > "$HELPER_MOD/Assembly-CSharp.dll.md5"
    # What it was made from: for the next install (cmd_install), the helper, and the app's list of what was left out
    if [ -f "$STAGE/patch.out" ]; then
        cp -f "$STAGE/patch.out" "$HELPER_MOD/patched-from.out" && patch_record "$clean" > "$HELPER_MOD/patched-from.txt"
    fi
    keep_original "$clean" || fail "couldn't update the backup of the original game file."
    if [ -n "${HSA_PREPARE_ONLY:-}" ]; then
        log "prepared $label ($sum) for the helper to install"
    else
        replace_game "$file" "$expected"
        [ "$(md5 -q "$GAME")" = "$sum" ] || fail "the game file didn't come out right; run this again."
        log "installed $label ($sum)"
    fi
    # The helper's verified copy is the one reused. The staging copy isn't a backup.
    rm -f "$file"
}

# What update-game needs, kept next to the mod: this script, the patcher, the hook list and the version
keep_update_kit() {
    [ "$HERE" = "$MODDIR" ] && return 0
    local f
    for f in hsa-rewrite.sh hsa-patcher hsa-patcher-x64 patcher-id.txt hooks.txt VERSION; do
        [ -f "$HERE/$f" ] || continue
        replace_file "$HERE/$f" "$MODDIR/$f" || fail "couldn't keep $f for future game updates."
    done
    chmod +x "$MODDIR/hsa-rewrite.sh" "$MODDIR/hsa-patcher" "$MODDIR/hsa-patcher-x64" 2>/dev/null
    log "kept the update kit in $MODDIR"
}

# Every game method and field the mod uses must exist in this game file. Hearthstone 37.2 (1 December
# 2026) changed the card lookups the mod calls, so those calls failed and a login popup went unread. The hooks can still
# match when this fails, so it's checked separately. Writes game-check.txt (the mod reads it when the game starts and
# says when something is missing) and prints how many are missing ("" if the check itself couldn't run).
check_mod_against_game() {
    local clean="$1" refs out="$STAGE/refcheck.out" missing ran=""
    refs="$STAGE/refs"
    rm -rf "$refs" && mkdir -p "$refs" && cp -f "$clean" "$refs/Assembly-CSharp.dll" || return 0
    : > "$out"
    if [ -f "$MODDIR/HearthstoneAccess.dll" ]; then
        "$PATCHER" refcheck "$MODDIR/HearthstoneAccess.dll" "$refs" "$MANAGED" >> "$out" 2>&1
        case $? in 0|5) ran=yes ;; *) log "couldn't check HearthstoneAccess.dll against the game" ;; esac
    fi
    rm -rf "$refs"
    cat "$out" >> "$LOG"
    [ -n "$ran" ] || return 0
    missing="$(grep -c '^MISSING ' "$out")"
    {
        echo "missing $missing"
        echo "game $(game_version)"
        echo "mod $(version)"
        grep '^MISSING ' "$out"
    } > "$MODDIR/game-check.txt"
    log "checked the mod against the game: $missing missing"
    echo "$missing"
}

# Run by the background helper when the game file is new: Hearthstone was updated. The game may already be starting,
# so this doesn't wait for it to close (the rename is safe while it runs; a game that already loaded the file gets
# the mod from the next start), but it replaces nothing if the game file changed again meanwhile.
cmd_update_game() {
    require_tools
    UPDATING_GAME=1
    local new sum report skipped missing
    take_update_lock 0
    [ "$(kind_of "$GAME")" = "clean" ] || fail "the game file isn't a clean Hearthstone file."
    sum="$(md5 -q "$GAME")"
    remember_clean "$GAME" "$sum" || fail "couldn't keep a verified backup of the new game file."
    new="$CLEANDIR/$sum.dll"
    log "Hearthstone was updated: new clean game file $sum ($(game_version))"
    mkdir -p "$STAGE" || fail "couldn't create $STAGE."
    report="$MODDIR/update-report.txt"
    make_game_file "$new" 1
    put_in_place "$sum" "$new"
    skipped="$(skipped_hooks)"
    {
        echo "$(date '+%Y-%m-%d %H:%M:%S') Hearthstone $(game_version), game file $sum"
        echo "Hooks left out because they no longer match the game: $skipped"
        grep '^skipped: ' "$STAGE/patch.out"
    } > "$report"
    missing="$(check_mod_against_game "$new")"
    if [ -n "$missing" ] && [ "$missing" != "0" ]; then
        # The helper checks for a newer version straight away when it sees this
        echo "Hearthstone was updated, and parts of Hearthstone Maccess don't match it yet, so some things may not work until Hearthstone Maccess is updated. If the game is already open, restart it."
    elif [ "$skipped" = "0" ]; then
        echo "Hearthstone Maccess is ready for the new version of Hearthstone. If the game is already open, restart it."
    else
        echo "Hearthstone Maccess is ready for the new version of Hearthstone, but $skipped of its game hooks no longer match, so some things may not be read. If the game is already open, restart it."
    fi
}

game_version() {
    /usr/libexec/PlistBuddy -c "Print :CFBundleVersion" "$HS/Hearthstone.app/Contents/Info.plist" 2>/dev/null || echo "unknown version"
}

cmd_status() {
    local kind
    kind="$(kind_of "$GAME")"
    case "$kind" in
        clean) echo "The game file is the original (no mod)." ;;
        rewrite) echo "Hearthstone Maccess is installed." ;;
        hsa) echo "Hearthstone Access (build 54 or another old build) is installed." ;;
        *) echo "The game file isn't one this script knows: Hearthstone was probably updated. Run install." ;;
    esac
    [ -f "$HELPER_MOD/installed-from.txt" ] && echo "Helper installs: $(head -1 "$HELPER_MOD/installed-from.txt")"
    [ -f "$ACC/.helper-status" ] && echo "Helper status: $(cat "$ACC/.helper-status")"
    [ -f "$MODDIR/update-report.txt" ] && echo "Last automatic update: $(head -2 "$MODDIR/update-report.txt" | tr '\n' ' ')"
    if [ -f "$MODDIR/HearthstoneAccess.log" ]; then
        echo "Last lines of the mod's log:"
        tail -5 "$MODDIR/HearthstoneAccess.log"
    fi
}

cmd_install() {
    require_tools
    require_closed
    local clean expected
    take_update_lock 60
    expected="$(md5 -q "$GAME")"
    clean="$(find_clean)"
    [ -n "$clean" ] || fail "couldn't find exactly one original game file for this version of Hearthstone. If Hearthstone was just updated, press Play in Battle.net once, quit, and run this again."
    log "using clean game file $(md5 -q "$clean")"

    # 1. The mod's own files (staged, then moved)
    mkdir -p "$STAGE" || fail "couldn't create $STAGE."
    cp -f "$HERE/HearthstoneAccess.dll" "$STAGE/" || fail "couldn't copy the mod files."
    # 2. The patched game file, checked before use
    # The game file prepared before is reused when the game, the hooks and the patcher are the same (14 December 2026,
    # player: updates take long; preparing it again took 8 of the 10 seconds, for the same file)
    if [ -f "$HELPER_MOD/patched-from.out" ] && [ "$(cat "$HELPER_MOD/patched-from.txt" 2>/dev/null)" = "$(patch_record "$clean")" ] &&
        cp -f "$HELPER_MOD/Assembly-CSharp.dll" "$STAGE/Assembly-CSharp.dll" 2>/dev/null &&
        [ "$(md5 -q "$STAGE/Assembly-CSharp.dll")" = "$(tr -d '[:space:]' < "$HELPER_MOD/Assembly-CSharp.dll.md5" 2>/dev/null)" ] &&
        cp -f "$HELPER_MOD/patched-from.out" "$STAGE/patch.out"; then
        log "the game file prepared before is reused: same game, hooks and patcher ($(md5 -q "$STAGE/Assembly-CSharp.dll"))"
    else
        # The app may meet a newer Hearthstone than this package was made for: it leaves out the hooks that no longer
        # match (as update-game does) rather than not installing at all
        make_game_file "$clean" "${HSA_PREPARE_ONLY:-0}"
    fi

    [ -n "${HSA_PREPARE_ONLY:-}" ] || require_original_target "$expected"
    # 3. Mod files into place, then the game file
    replace_file "$STAGE/HearthstoneAccess.dll" "$MODDIR/HearthstoneAccess.dll" || fail "couldn't install HearthstoneAccess.dll."
    if [ -d "$HERE/Strings" ]; then
        mkdir -p "$MODDIR/Strings" && cp -Rf "$HERE/Strings/." "$MODDIR/Strings/" || fail "couldn't install the mod's messages."
    fi
    # Sound cues, where the mod plays them from
    if [ -d "$HERE/Sounds" ]; then
        mkdir -p "$ACC/Sounds" && cp -f "$HERE/Sounds/"*.wav "$ACC/Sounds/" || fail "couldn't install the sounds."
    fi
    put_in_place "$expected" "$clean"
    rm -f "$STAGE/HearthstoneAccess.dll"
    rm -f "$ACC/.helper-disabled"
    keep_update_kit
    check_mod_against_game "$clean" > /dev/null
    if [ -n "${HSA_PREPARE_ONLY:-}" ]; then
        echo "prepared $(skipped_hooks)"
        return 0
    fi
    echo "Done: Hearthstone Maccess is installed. Start Hearthstone from Battle.net as usual."
}

cmd_clean() {
    require_closed
    local clean expected
    expected="$(md5 -q "$GAME")"
    clean="$(find_clean)"
    [ -n "$clean" ] || fail "couldn't find the original game file for this version."
    touch "$ACC/.helper-disabled"
    replace_game "$clean" "$expected"
    [ "$(kind_of "$GAME")" = "clean" ] || fail "the game file didn't come out right."
    log "original game file put back; helper disabled"
    echo "Done: the original game file is back and the background helper is paused. Run install to use the mod again."
}

case "${1:-status}" in
    status) cmd_status ;;
    install) cmd_install ;;
    prepare) HSA_PREPARE_ONLY=1; cmd_install ;;
    clean) cmd_clean ;;
    update-game) cmd_update_game ;;
    *) echo "usage: $0 status | install | prepare | clean | update-game"; exit 2 ;;
esac
