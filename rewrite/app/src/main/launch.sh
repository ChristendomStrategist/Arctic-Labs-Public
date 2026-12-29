#!/bin/bash
# Hearthstone Maccess for Mac: installs, updates and removes the mod. Up to Rewrite 0.4.1 it was called Hearthstone
# Access for Mac.
#
# The mod's own installer (Resources/rewrite/hsa-rewrite.sh prepare) makes the game file on this Mac from Hearthstone's
# original file, so the app carries no game code and works for any Hearthstone version its hooks still fit; the
# background helper then puts that file in the game, and when Hearthstone updates, the helper has the mod prepare
# itself again (hsa-rewrite.sh update-game).
#
# The app runs this script; Contents/MacOS/HearthstoneAccess is a small launcher for it, so that macOS treats
# what it does as this app. Everything it does is logged to ~/Library/Logs/Hearthstone Maccess.log
#
# How the mod stays installed: Battle.net puts the original game file back whenever you press Play. A background
# helper ("Hearthstone Access Helper.app" in /Applications/Hearthstone/Accessibility, started at login by the
# LaunchAgent com.hearthstoneaccess.keepmod) puts the mod back straight away. Only the helper ever changes
# Hearthstone.app. macOS can ask for App Management permission again if the signed helper changes.

set -u
export PATH="/usr/local/share/dotnet:/usr/local/bin:/opt/homebrew/bin:$HOME/.dotnet:/usr/bin:/bin:/usr/sbin:/sbin"

RES="$(cd "$(dirname "$0")" && pwd)"
APP="$(cd "$RES/../.." && pwd)"
# TITLE, VERSION, UPDATE_REPO, HELPER_BUNDLE_ID and MOD_SUM, written when the app is built
. "$RES/app-info.sh"

HS="/Applications/Hearthstone"
ACC="$HS/Accessibility"
# What's installed (installed_label and the like), and newer versions (release_fetch, release_get_app)
. "$RES/update.sh"
# say(): the same voice and speed as the mod's system voice
. "$RES/speak.sh"
. "$RES/uninstall.sh" || exit 1
GAME_APP="$HS/Hearthstone.app"
GAME_DLL="$GAME_APP/Contents/Resources/Data/Managed/Assembly-CSharp.dll"
GAME_BINARY="Hearthstone.app/Contents/MacOS/Hearthstone"
STRINGS="$HS/Strings/enUS"
MOD_DIR="$ACC/mod"
PREVIOUS_MODS="$MOD_DIR/previous-mods.txt"
BACKUP="$ACC/backup/Assembly-CSharp.original.dll"
REWRITE="$RES/rewrite"
LABEL="com.hearthstoneaccess.keepmod"
AGENT="$HOME/Library/LaunchAgents/$LABEL.plist"
DOMAIN="gui/$(id -u)"
HELPER_NAME="Hearthstone Access Helper.app"
HELPER_APP="$ACC/$HELPER_NAME"
HELPER_EXE="$HELPER_APP/Contents/MacOS/HearthstoneAccessHelper"
INSTALLED_APP="$ACC/Hearthstone Maccess.app"
OLD_NAMED_APP="$ACC/Hearthstone Access.app"
# Asks the mod to close Hearthstone (it watches for this file in the game)
QUIT_REQUEST="$ACC/.quit-game-request"
STATUS="$ACC/.helper-status"
REQUEST="$ACC/.helper-request"
DISABLED="$ACC/.helper-disabled"
LOG="$HOME/Library/Logs/Hearthstone Maccess.log"
APP_MANAGEMENT_SETTINGS="x-apple.systempreferences:com.apple.preference.security?Privacy_AppBundles"
LOGIN_ITEMS_SETTINGS="x-apple.systempreferences:com.apple.LoginItems-Settings.extension"

ITEM_INSTALL="Install Hearthstone Maccess"
ITEM_UPDATE="Update Hearthstone Maccess"
ITEM_REPAIR="Repair Hearthstone Maccess"
ITEM_BUILD="Install this build"
ITEM_REMOVE="Remove Hearthstone Maccess"
ITEM_REMAINS="Remove remaining Maccess files"
ITEM_PHRASES="Change what the mod says"
ITEM_DETAILS="Installation details"
ITEM_LOGS="Open logs"
ITEM_README="Read me"
ITEM_CHECK="Check for updates"
ITEM_QUIT="Quit"
MENU_WORK=""
CHECK_PID=""
PROGRESS_FILE=""

log() { echo "$(date '+%Y-%m-%d %H:%M:%S') $*" >> "$LOG"; }

# The log goes on from the one under the mod's old name, and starts again past 1 MB (the last one is kept)
open_log() {
    mkdir -p "$(dirname "$LOG")"
    [ -e "$LOG" ] || mv "$(dirname "$LOG")/Hearthstone Access.log" "$LOG" 2>/dev/null
    [ "$(stat -f %z "$LOG" 2>/dev/null || echo 0)" -le 1000000 ] || mv -f "$LOG" "${LOG%.log} (older).log"
    log "---- $TITLE $VERSION started from $APP"
}

md5_of() {
    [ -f "$1" ] || return 0
    if [ -s "$1.md5" ] && [ "$1.md5" -nt "$1" ]; then
        cat "$1.md5"
    else
        md5 -q "$1" 2>/dev/null
    fi
}
game_build() { grep -aoE '[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+' "$HS/.product.db" 2>/dev/null | head -1; }

# dialog MESSAGE BUTTON... : shows a dialog and prints the button chosen. The last button is the default one.
# Prints "Cancel" if the dialog was cancelled.
dialog() {
    local message="$1"
    shift
    # An automatic update (from the background helper) shows nothing: whatever would have asked is left as it is
    if [ -n "${AUTO:-}" ]; then
        log "automatic update, no dialog: $message"
        echo "Cancel"
        return 0
    fi
    osascript - "$TITLE" "$message" "$@" 2>/dev/null <<'APPLESCRIPT'
on run argv
    set theTitle to item 1 of argv
    set theMessage to item 2 of argv
    set theButtons to items 3 thru -1 of argv
    activate
    try
        set answer to display dialog theMessage with title theTitle buttons theButtons default button (count of theButtons) with icon note
        return button returned of answer
    on error number -128
        return "Cancel"
    end try
end run
APPLESCRIPT
}

# Match by label so inserting an update never moves focus to a different action.
choose() {
    local prompt="$1" selected="$2"
    shift 2
    osascript - "$TITLE" "$prompt" "$selected" "${CANCEL_LABEL:-Quit}" "${DOCUMENT_OPEN:-}" "$@" 2>/dev/null <<'APPLESCRIPT'
on run argv
    set theTitle to item 1 of argv
    set thePrompt to item 2 of argv
    set currentItem to item 3 of argv
    set cancelLabel to item 4 of argv
    set theItems to items 6 thru -1 of argv
    if theItems does not contain currentItem then set currentItem to item 1 of theItems
    if item 5 of argv is "" then activate
    set picked to choose from list theItems with title theTitle with prompt thePrompt default items {currentItem} OK button name "Continue" cancel button name cancelLabel
    if picked is false then return ""
    return item 1 of picked
end run
APPLESCRIPT
}

# Speak only if the operation is still in progress after a short pause. The marker
# belongs to this operation alone. Never stall an install waiting for the voice.
begin_progress() {
    [ -z "${AUTO:-}" ] || return 0
    end_progress
    PROGRESS_FILE="$(mktemp "${TMPDIR:-/tmp}/maccess-progress.XXXXXX")" || return 0
    (sleep 2; [ -f "$PROGRESS_FILE" ] && say "$1") </dev/null >/dev/null 2>&1 &
}

end_progress() {
    [ -z "$PROGRESS_FILE" ] || rm -f "$PROGRESS_FILE"
    PROGRESS_FILE=""
}

# Shows a problem, with a button that opens the log in TextEdit
problem() {
    log "problem: $*"
    # A copy that's easy to find (and to send with a bug report), in place of the one under the old name
    if [ -d "$ACC" ]; then
        [ -f "$ACC/Hearthstone Access app.log" ] && mv -f "$ACC/Hearthstone Access app.log" "$ACC/Hearthstone Maccess app.log"
        cp -f "$LOG" "$ACC/Hearthstone Maccess app.log" 2>/dev/null
    fi
    local answer
    answer="$(dialog "$*" "Open Log" "OK")"
    if [ "$answer" = "Open Log" ]; then
        open -e "$LOG"
    fi
}

is_installed() {
    [ -f "$AGENT" ] || [ -d "$HELPER_APP" ] || [ -f "$MOD_DIR/Assembly-CSharp.dll" ] ||
        [ -s "$MOD_DIR/installed-from.txt" ]
}

is_known_mod() {
    [ -n "$1" ] || return 1
    [ "$1" = "$(md5_of "$MOD_DIR/Assembly-CSharp.dll")" ] && return 0
    grep -qx "$1" "$PREVIOUS_MODS" 2>/dev/null
}

# What a game file is: clean (Hearthstone's own), rewrite, hsa (an older Hearthstone Access build), or other
kind_of() {
    local patcher="$ACC/.hsa-patcher-check" src="$REWRITE/hsa-patcher"
    # Intel Macs use the x64 patcher, as the installer does
    if [ "$(uname -m)" = "x86_64" ] && [ -f "$REWRITE/hsa-patcher-x64" ]; then
        src="$REWRITE/hsa-patcher-x64"
    fi
    if [ ! -x "$patcher" ] || ! cmp -s "$src" "$patcher"; then
        mkdir -p "$ACC" && cp -f "$src" "$patcher" && xattr -d com.apple.quarantine "$patcher" 2>/dev/null; chmod +x "$patcher"
    fi
    # The patcher reads the game's own libraries (mscorlib and the rest) from the game's Managed folder: without
    # HSA_MANAGED it can't read a clean game file, so the backup looked unrecognised
    HSA_MANAGED="$(dirname "$GAME_DLL")" "$patcher" inspect "$1" 2>/dev/null | head -1
}

remember_mod() {
    [ -n "$1" ] || return 0
    mkdir -p "$MOD_DIR"
    grep -qx "$1" "$PREVIOUS_MODS" 2>/dev/null || echo "$1" >> "$PREVIOUS_MODS"
}

ensure_game_closed() {
    while pgrep -f "$GAME_BINARY" >/dev/null 2>&1; do
        local answer
        answer="$(dialog "Hearthstone is running. Quit Hearthstone, then choose Try Again." "Cancel" "Try Again")"
        [ "$answer" = "Try Again" ] || return 1
    done
    return 0
}

# Hearthstone's original game file must be known: it's in the game, or it's the backup taken when the mod that's in the
# game now was installed. (hsa-rewrite.sh makes the mod's game file from it and keeps the backup.)
detect_original() {
    local game_md5 kind original
    game_md5="$(md5_of "$GAME_DLL")"
    if [ -z "$game_md5" ]; then
        problem "Hearthstone's game files are incomplete. Open Battle.net, let it finish updating or repairing Hearthstone, then try again."
        return 1
    fi
    kind="$(kind_of "$GAME_DLL")"
    if [ "$kind" = "clean" ]; then
        original="$game_md5"
    elif [ -f "$BACKUP" ] && [ "$(kind_of "$BACKUP")" = "clean" ] && { [ "$kind" = "rewrite" ] || [ "$kind" = "hsa" ] || is_known_mod "$game_md5"; }; then
        remember_mod "$game_md5"
        original="$(md5 -q "$BACKUP")"
    else
        problem "Hearthstone has a changed game file that Hearthstone Maccess doesn't recognise. In Battle.net, select Hearthstone, open the options menu next to Play, choose Scan and Repair and wait for it to finish. Then try again."
        return 1
    fi
    log "game $(game_build), game file $game_md5 ($kind), original $original"
    return 0
}

write_agent() {
    mkdir -p "$HOME/Library/LaunchAgents"
    cat > "$AGENT" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>Label</key>
    <string>$LABEL</string>
    <key>ProgramArguments</key>
    <array>
        <string>$HELPER_EXE</string>
        <string>--watch</string>
        <string>$GAME_DLL</string>
    </array>
    <key>RunAtLoad</key>
    <true/>
    <key>KeepAlive</key>
    <true/>
    <key>ProcessType</key>
    <string>Background</string>
    <key>AssociatedBundleIdentifiers</key>
    <array>
        <string>$HELPER_BUNDLE_ID</string>
    </array>
</dict>
</plist>
PLIST
}

# Puts the helper app, its script and the LaunchAgent in place. The helper app is only replaced when it has
# changed, because macOS ties its App Management permission to the exact app.
install_helper() {
    local staging="$ACC/.helper-staging"
    HELPER_CHANGED=""
    rm -rf "$staging"
    if ! { mkdir -p "$staging" && tar -xf "$RES/helper.tar" -C "$staging"; } >>"$LOG" 2>&1; then
        problem "Couldn't set up the background helper in /Applications/Hearthstone/Accessibility."
        return 1
    fi
    xattr -dr com.apple.quarantine "$staging" 2>/dev/null
    if [ -d "$HELPER_APP" ] && diff -rq "$staging/$HELPER_NAME" "$HELPER_APP" >/dev/null 2>&1; then
        rm -rf "$staging"
    elif ! { HELPER_CHANGED=yes && launchctl bootout "$DOMAIN/$LABEL" >/dev/null 2>&1;
             rm -rf "$HELPER_APP" && mv "$staging/$HELPER_NAME" "$HELPER_APP" && rm -rf "$staging"; } >>"$LOG" 2>&1; then
        problem "Couldn't replace Hearthstone Access Helper in /Applications/Hearthstone/Accessibility. Delete it there, then try again."
        return 1
    fi
    # Replaced in one step, so nothing ever runs half a script
    if ! cmp -s "$RES/keep-mod-installed.sh" "$ACC/keep-mod-installed.sh" &&
        ! { cp -f "$RES/keep-mod-installed.sh" "$ACC/.keep-mod-installed.sh.new" &&
            mv -f "$ACC/.keep-mod-installed.sh.new" "$ACC/keep-mod-installed.sh"; } >>"$LOG" 2>&1; then
        problem "Couldn't set up the background helper."
        return 1
    fi
    # The update check, for the helper's spoken notice of a newer version
    { cp -f "$RES/update.sh" "$ACC/.update.sh.new" && mv -f "$ACC/.update.sh.new" "$ACC/update.sh" &&
        cp -f "$RES/speak.sh" "$ACC/.speak.sh.new" && mv -f "$ACC/.speak.sh.new" "$ACC/speak.sh" &&
        printf 'UPDATE_REPO=%q\n' "$UPDATE_REPO" > "$ACC/.update-repo"; } >>"$LOG" 2>&1
    local agent_before
    agent_before="$(cat "$AGENT" 2>/dev/null)"
    if ! write_agent >>"$LOG" 2>&1; then
        problem "Couldn't set up the background helper."
        return 1
    fi
    [ "$agent_before" = "$(cat "$AGENT" 2>/dev/null)" ] || HELPER_CHANGED=yes
    # Left over from the installer script in the first beta
    rm -f "$ACC/.mod-installed-stamp"
}

# Keeps a copy of this app next to the mod, so it can be opened again to update or remove it
copy_app() {
    local here
    here="$(cd "$APP" && pwd -P)"
    if [ ! -L "$OLD_NAMED_APP" ] && [ "$here" = "$(cd "$OLD_NAMED_APP" 2>/dev/null && pwd -P)" ]; then
        # The updater of a version under the mod's old name put this app there: it only has to get its new name
        rm -rf "$INSTALLED_APP"
        mv "$OLD_NAMED_APP" "$INSTALLED_APP" >>"$LOG" 2>&1 || return 1
        link_old_name
        return 0
    fi
    # Same-version builds can update only the app or helper. Compare the signed resource lists too.
    if [ "$here" != "$(cd "$INSTALLED_APP" 2>/dev/null && pwd -P)" ] &&
        ! { cmp -s "$RES/app-info.sh" "$INSTALLED_APP/Contents/Resources/app-info.sh" &&
            cmp -s "$APP/Contents/_CodeSignature/CodeResources" "$INSTALLED_APP/Contents/_CodeSignature/CodeResources"; }; then
        rm -rf "$INSTALLED_APP.new"
        if ditto "$APP" "$INSTALLED_APP.new" >>"$LOG" 2>&1; then
            xattr -dr com.apple.quarantine "$INSTALLED_APP.new" 2>/dev/null
            rm -rf "$INSTALLED_APP" && mv "$INSTALLED_APP.new" "$INSTALLED_APP" || return 1
        else
            rm -rf "$INSTALLED_APP.new"
            log "couldn't keep a copy of the app in $ACC"
            return 1
        fi
    fi
    # The copy a version under the old name kept
    if [ -d "$OLD_NAMED_APP" ] && [ ! -L "$OLD_NAMED_APP" ]; then
        local kept="$ACC/_to_delete/Hearthstone Access (the old name).app"
        { mkdir -p "$ACC/_to_delete" && rm -rf "$kept" && mv "$OLD_NAMED_APP" "$kept"; } >>"$LOG" 2>&1 && link_old_name
    fi
    return 0
}

# In place of the app under the old name, a hidden link to the installed one: this script may be running from that path,
# and an older download of the app, a Dock item or an alias still opens the installed app through it
link_old_name() {
    { ln -s "$(basename "$INSTALLED_APP")" "$OLD_NAMED_APP" && chflags -h hidden "$OLD_NAMED_APP"; } >>"$LOG" 2>&1
    log "the app in the Accessibility folder is now $(basename "$INSTALLED_APP")"
}

# (Re)starts the helper with a request for it, and prints what it reports back (empty if it doesn't answer)
run_helper() {
    local request="$1"
    rm -f "$STATUS"
    echo "$request" > "$REQUEST"
    [ "$request" = "install" ] && rm -f "$DISABLED"
    local i
    if [ -z "${HELPER_CHANGED:-}" ] && launchctl print "$DOMAIN/$LABEL" >/dev/null 2>&1; then
        # Running and unchanged: restart it in place, so it reads the request
        launchctl kickstart -k "$DOMAIN/$LABEL" >>"$LOG" 2>&1
    else
        launchctl bootout "$DOMAIN/$LABEL" >/dev/null 2>&1
        for i in $(seq 1 50); do
            launchctl print "$DOMAIN/$LABEL" >/dev/null 2>&1 || break
            sleep 0.1
        done
        for i in 1 2 3 4 5; do
            launchctl bootstrap "$DOMAIN" "$AGENT" >>"$LOG" 2>&1 && break
            sleep 0.5
        done
        HELPER_CHANGED=""
    fi
    for i in $(seq 1 150); do
        if [ -s "$STATUS" ]; then
            cat "$STATUS"
            return 0
        fi
        sleep 0.1
    done
    return 1
}

# Asks the helper to put the mod in the game, and helps with whatever stops it
activate_mod() {
    local status answer
    status="$(run_helper install)"
    while true; do
        log "helper: ${status:-no answer}"
        case "$status" in
            installed*)
                return 0
                ;;
            blocked*)
                answer="$(dialog "macOS stopped Hearthstone Maccess from changing Hearthstone. To allow it:

1. Choose Open Settings. System Settings opens at Privacy & Security, App Management.
2. Turn on Hearthstone Access Helper (the mod's helper has kept its old name). If it isn't in the list, use the Add button below the list and choose it from Applications, Hearthstone, Accessibility.
3. Come back here and choose Try Again." "Cancel" "Open Settings" "Try Again")"
                case "$answer" in
                    "Open Settings")
                        open "$APP_MANAGEMENT_SETTINGS"
                        continue
                        ;;
                    "Try Again")
                        status="$(run_helper install)"
                        continue
                        ;;
                    *)
                        return 1
                        ;;
                esac
                ;;
            "")
                answer="$(dialog "The Hearthstone Maccess background helper didn't start. In System Settings, General, Login Items & Extensions, make sure Hearthstone Access Helper (the mod's helper has kept its old name) is allowed to run in the background, then choose Try Again." "Cancel" "Open Settings" "Try Again")"
                case "$answer" in
                    "Open Settings")
                        open "$LOGIN_ITEMS_SETTINGS"
                        continue
                        ;;
                    "Try Again")
                        status="$(run_helper install)"
                        continue
                        ;;
                    *)
                        return 1
                        ;;
                esac
                ;;
            game-updated*|deferred*)
                problem "Hearthstone's game file changed while installing. If Battle.net is updating Hearthstone, wait for it to finish, then open Hearthstone Maccess again."
                return 1
                ;;
            *)
                problem "The background helper reported a problem: $status"
                return 1
                ;;
        esac
    done
}

# Prepares the mod: its files in Accessibility/HearthstoneAccess, its game file (made here from the original) in
# Accessibility/mod, where the helper installs it from, and the backup of the original. Then the helper puts it in the
# game.
install_mod() {
    log "installing $TITLE $VERSION over ${1:-nothing}"
    local result
    if ! {
        mkdir -p "$MOD_DIR" "$STRINGS" &&
        remember_mod "$(md5_of "$MOD_DIR/Assembly-CSharp.dll")" &&
        cp -f "$REWRITE/Strings/enUS/ACCESSIBILITY.txt" "$STRINGS/ACCESSIBILITY.txt"
    } >>"$LOG" 2>&1; then
        problem "Couldn't copy the mod's files into the Hearthstone folder."
        return 1
    fi
    # Run from a copy without the download's quarantine mark, which would stop macOS from running the patcher
    local kit="$ACC/.rewrite-staging"
    rm -rf "$kit"
    if ! { ditto "$REWRITE" "$kit" &&
        { xattr -dr com.apple.quarantine "$kit" 2>/dev/null || true; } &&
        chmod +x "$kit/hsa-rewrite.sh" "$kit/hsa-patcher" "$kit/hsa-patcher-x64" 2>/dev/null; } >>"$LOG" 2>&1; then
        rm -rf "$kit"
        problem "Couldn't copy the mod's files into the Hearthstone folder."
        return 1
    fi
    begin_progress "Preparing Hearthstone Maccess."
    result="$("$kit/hsa-rewrite.sh" prepare 2>>"$LOG")"
    end_progress
    rm -rf "$kit"
    log "hsa-rewrite.sh: $result"
    case "$result" in
        "prepared "*) ;;
        *)
            problem "Hearthstone Maccess couldn't get ready for this version of Hearthstone. ${result#Not done: }"
            return 1
            ;;
    esac
    SKIPPED_HOOKS="${result#prepared }"
    begin_progress "Starting the background helper."
    install_helper || { end_progress; unfinished_update; return 1; }
    APP_COPY_FAILED=""
    copy_app || APP_COPY_FAILED=yes
    activate_mod || { end_progress; unfinished_update; return 1; }
    end_progress
}

# The updated file waits in Accessibility/mod until the helper can replace the
# game file. Speak the warning even when an automatic update shows no dialog.
unfinished_update() {
    log "update not finished: the new game file waits in $MOD_DIR for the helper"
    if [ -n "${AUTO:-}" ]; then
        say "Hearthstone Maccess couldn't finish updating. Open the Hearthstone Maccess app and choose Repair Hearthstone Maccess."
    fi
}

# finished LABEL: says it's done. LABEL is what was installed before.
finished() {
    local note="" updated="Hearthstone Maccess is updated to $VERSION."
    case "$1" in
        "$TITLE $VERSION")
            updated="Hearthstone Maccess $VERSION is repaired."
            if [ -n "${OTHER_BUILD:-}" ]; then updated="Hearthstone Maccess $VERSION, build $KIT_BUILD, is installed."; fi ;;
        "Hearthstone Access"*) updated="The mod is updated and has a new name: Hearthstone Maccess, version $VERSION." ;;
    esac
    if [ "${SKIPPED_HOOKS:-0}" != "0" ] && [ -n "${SKIPPED_HOOKS:-}" ]; then
        note="

This version of Hearthstone is newer than this app, and $SKIPPED_HOOKS of the mod's game hooks no longer fit it, so some things may not be read. A newer version of Hearthstone Maccess will fix that."
    fi
    if [ -n "${APP_COPY_FAILED:-}" ]; then
        note="$note

The installer couldn't be saved. Repair from the game may be unavailable. Keep this download and retry Repair from it."
    fi
    if [ -n "${AUTO:-}" ]; then
        log "automatic update finished"
        say "$updated$note"
        return 0
    fi
    if [ -n "${RESTART_GAME:-}" ] && [ -z "$note" ]; then
        say "$updated Starting Hearthstone."
        return 0
    fi
    if [ -n "${WAS_INSTALLED:-}" ]; then
        dialog "$updated$note" "OK" >/dev/null
        return 0
    fi
    dialog "Hearthstone Maccess $VERSION is installed.$note

Open Battle.net and press Play." "OK" >/dev/null
}

action_install() {
    ensure_game_closed || return 1
    menu_still_current || return 1
    detect_original || return 1
    local before
    before="$(installed_label)"
    install_mod "$before" || return 1
    finished "$before"
    return 0
}

# Lets the player reword the mod's messages (phrases.js); the game can be running
action_phrases() {
    log "changing messages"
    osascript -l JavaScript "$RES/phrases.js" "$HS" "$TITLE" "$RES/phrases-catalog.json" >>"$LOG" 2>&1 ||
        problem "The message editor stopped unexpectedly."
}

action_remove() {
    local answer reason mode=complete
    if [ "${1:-}" != remaining ]; then
        answer="$(dialog "Remove Hearthstone Maccess? Both options restore Hearthstone and stop the background helper. Keep settings also keeps your wording, logs and backups." "Uninstall and keep settings" "Complete uninstall" "Cancel")"
        case "$answer" in
            "Uninstall and keep settings") mode=keep ;;
            "Complete uninstall") ;;
            *) return 1 ;;
        esac
    fi
    if [ "$mode" = complete ]; then
        answer="$(dialog "Permanently delete your Maccess settings, saved wording, logs, installed app copy and Maccess backups, including archived copies in _to_delete? This cannot be undone." "Delete Maccess files" "Cancel")"
        [ "$answer" = "Delete Maccess files" ] || return 1
    fi
    ensure_game_closed && menu_still_current || return 1
    begin_progress "Restoring Hearthstone and removing Maccess."
    if reason="$(maccess_uninstall "$mode" 2>&1)"; then
        end_progress
        if [ "$mode" = complete ]; then
            dialog "Hearthstone Maccess and its saved data have been removed." "OK" >/dev/null
        else
            log "removed, settings kept"
            dialog "Hearthstone Maccess is removed. Your settings and saved wording are kept." "OK" >/dev/null
        fi
        return 0
    fi
    end_progress
    dialog "${reason:-Could not finish removing Hearthstone Maccess. Check file permissions and try again.}" "OK" >/dev/null
    return 1
}

# version_newer A B: true when version A (such as 37.10) is newer than B (37.9)
version_newer() {
    local a="$1" b="$2" x y
    while [ -n "$a" ] || [ -n "$b" ]; do
        x="${a%%.*}"; y="${b%%.*}"
        [ "${x:-0}" -gt "${y:-0}" ] && return 0
        [ "${x:-0}" -lt "${y:-0}" ] && return 1
        [ "$a" = "${a#*.}" ] && a="" || a="${a#*.}"
        [ "$b" = "${b#*.}" ] && b="" || b="${b#*.}"
    done
    return 1
}

# True when a newer version is installed than this copy of the app has (an old download opened again)
installed_is_newer() {
    local installed
    installed="$(installed_number)"
    [ -n "$installed" ] && version_newer "$installed" "$VERSION"
}

# True when this app's version isn't the one installed, and isn't older than it
update_available() {
    ! installed_is_newer && [ "$(installed_label)" != "$TITLE $VERSION" ]
}

# Downloads the newer version found by release_fetch, puts the new app in the
# Accessibility folder (the old one goes to _to_delete), then opens it to update the mod (one more dialog: done).
# "from-game": Hearthstone keeps running while it downloads, then it's quit, and the new app starts it again.
action_online_update() {
    local mode="${1:-}"
    if [ "$mode" = "from-game" ]; then
        say "Downloading Hearthstone Maccess $RELEASE_VERSION." &
    else
        ensure_game_closed || return 1
        begin_progress "Downloading Hearthstone Maccess $RELEASE_VERSION."
    fi
    local work="$ACC/.update-download" app line
    log "updating to $RELEASE_VERSION from GitHub"
    if ! app="$(release_get_app "$UPDATE_ASSET_MAIN" "local.hearthstoneaccess.macport" "$work/main")"; then
        end_progress
        rm -rf "$work"
        problem "Couldn't download Hearthstone Maccess $RELEASE_VERSION. Check your internet connection and try again, or download it from the project's release page: $RELEASE_PAGE"
        return 1
    fi
    end_progress
    menu_still_current || { rm -rf "$work"; return 1; }
    local before="$ACC/_to_delete/Hearthstone Maccess (before the update).app"
    mkdir -p "$ACC/_to_delete"
    rm -rf "$before"
    [ -d "$INSTALLED_APP" ] && mv -f "$INSTALLED_APP" "$before"
    if ! ditto "$app" "$INSTALLED_APP" 2>>"$LOG"; then
        rm -rf "$INSTALLED_APP" "$work"
        mv -f "$before" "$INSTALLED_APP" 2>/dev/null
        problem "Couldn't put Hearthstone Maccess $RELEASE_VERSION in the Hearthstone folder."
        return 1
    fi
    rm -rf "$work"
    log "new app in place; opening it to update the mod"
    if [ "$mode" = "auto" ]; then
        open -n -g "$INSTALLED_APP" --args update auto
    elif [ "$mode" = "fresh" ]; then
        open -n "$INSTALLED_APP" --args update fresh
    elif [ "$mode" = "from-game" ]; then
        if ! quit_game; then
            problem "Hearthstone didn't close, so the update isn't installed yet. Quit Hearthstone, then open the Hearthstone Maccess app in the Accessibility folder and choose Update."
            return 0
        fi
        open -n "$INSTALLED_APP" --args update restart
    else
        open -n "$INSTALLED_APP" --args update
    fi
}

# Ask the mod for a normal exit. Only the updater has a fallback that stops the process.
quit_game() {
    if ! pgrep -f "$GAME_BINARY" >/dev/null 2>&1; then
        [ "${1:-}" != repair ]
        return
    fi
    log "asking the mod to close Hearthstone"
    if [ "${1:-}" = repair ]; then
        # An empty request means update. Link the complete marker into place without
        # overwriting another request or exposing an empty file to the game.
        local tmp="$QUIT_REQUEST.$$"
        if ! { printf 'repair' > "$tmp" && ln "$tmp" "$QUIT_REQUEST"; }; then
            rm -f "$tmp"
            return 1
        fi
        rm -f "$tmp"
        say "Closing Hearthstone to repair Hearthstone Maccess." &
    else
        say "Closing Hearthstone to install the update." &
        touch "$QUIT_REQUEST"
    fi
    local i
    for i in $(seq 1 40); do
        if ! pgrep -f "$GAME_BINARY" >/dev/null 2>&1; then
            rm -f "$QUIT_REQUEST"
            return 0
        fi
        sleep 0.5
    done
    rm -f "$QUIT_REQUEST"
    if [ "${1:-}" = repair ]; then
        ! pgrep -f "$GAME_BINARY" >/dev/null 2>&1
        return
    fi
    log "Hearthstone didn't close; stopping it"
    pkill -TERM -f "$GAME_BINARY" >/dev/null 2>&1
    for i in $(seq 1 30); do
        pgrep -f "$GAME_BINARY" >/dev/null 2>&1 || return 0
        sleep 0.5
    done
    return 1
}

# Starts Hearthstone again through Battle.net (its --exec="launch WTCG", what Play does), so Battle.net signs it in.
# Starting the game itself, even with Battle.net's own arguments, got as far as the login and then the fatal error
# screen ("unable to log you in through the Blizzard services"): the sign-in comes from Battle.net, not the arguments.
# If Hearthstone doesn't start, opens Battle.net and asks for Play instead.
relaunch_game() {
    local bnet=""
    for bnet in "/Applications/Battle.net.app" "$HOME/Applications/Battle.net.app"; do
        [ -x "$bnet/Contents/MacOS/Battle.net" ] && break
        bnet=""
    done
    local i started=""
    if [ -n "$bnet" ]; then
        log "starting Hearthstone through Battle.net"
        # Battle.net running: this hands the command to it. Not running: this starts it, and it launches the game once signed in.
        ( "$bnet/Contents/MacOS/Battle.net" --exec="launch WTCG" >/dev/null 2>&1 & )
        for i in $(seq 1 120); do
            if pgrep -f "$GAME_BINARY" >/dev/null 2>&1; then started=yes; break; fi
            sleep 0.5
        done
    fi
    if [ -n "$started" ]; then
        log "Hearthstone started"
        return 0
    fi
    log "Hearthstone didn't start; opening Battle.net"
    open -a "Battle.net" >/dev/null 2>&1
    if [ "${1:-}" = repair ]; then
        say "Hearthstone Maccess is repaired. Press Play in Battle.net to start Hearthstone."
    else
        say "Hearthstone Maccess is updated. Press Play in Battle.net to start Hearthstone."
    fi
}

# Back to the game after a check from the mod options, if it's still running
back_to_game() {
    pgrep -f "$GAME_BINARY" >/dev/null 2>&1 && open "$GAME_APP" >/dev/null 2>&1
    return 0
}

# A repair and an update from F3 must not compete for the same quit request or game files.
lock_from_game() {
    # Chosen twice: the second one leaves it to the first (a lock older than 15 minutes is left over from a crash)
    local lock="$ACC/.update-check-running"
    [ -d "$lock" ] && [ -n "$(find "$lock" -maxdepth 0 -mmin +15 2>/dev/null)" ] && rmdir "$lock" 2>/dev/null
    if ! mkdir "$lock" 2>/dev/null; then
        log "another check or repair is open (from the game)"
        return 1
    fi
    trap 'rmdir "$ACC/.update-check-running" 2>/dev/null' EXIT
}

# F3 repairs only from this installation. Two local builds can have the same version.
repair_source_ready() {
    [ "$APP" -ef "$INSTALLED_APP" ] && [ -f "$GAME_DLL" ] && [ ! -f "$DISABLED" ] &&
        [ "$(installed_label)" = "$TITLE $VERSION" ] &&
        [ -s "$REWRITE/hooks.txt" ] && [ -f "$REWRITE/hsa-rewrite.sh" ] &&
        [ -f "$REWRITE/hsa-patcher" ] && [ -f "$REWRITE/hsa-patcher-x64" ] &&
        [ -s "$REWRITE/Strings/enUS/ACCESSIBILITY.txt" ] && [ -s "$RES/helper.tar" ] &&
        [ -n "${MOD_SUM:-}" ] && [ "$(md5 -q "$REWRITE/HearthstoneAccess.dll" 2>/dev/null)" = "$MOD_SUM" ] &&
        { [ ! -f "$ACC/HearthstoneAccess/HearthstoneAccess.dll" ] ||
          cmp -s "$REWRITE/HearthstoneAccess.dll" "$ACC/HearthstoneAccess/HearthstoneAccess.dll"; }
}

action_repair_from_game() {
    lock_from_game || return 0
    pgrep -f "$GAME_BINARY" >/dev/null 2>&1 || return 0
    local answer unavailable="The installed app is incomplete or doesn't match the mod. Quit Hearthstone and open Hearthstone Maccess from the disk image or extracted ZIP to repair it."
    if ! repair_source_ready; then
        problem "$unavailable"
    else
        answer="$(dialog "Repair Hearthstone Maccess $VERSION? This closes Hearthstone, reinstalls the same version from this Mac and starts Hearthstone again. Your settings are kept." "Repair" "Cancel")"
        log "repair from the game: ${answer:-cancelled}"
        if [ "$answer" = "Repair" ]; then
            if ! pgrep -f "$GAME_BINARY" >/dev/null 2>&1; then
                return 0
            elif ! repair_source_ready; then
                problem "$unavailable"
            elif ! quit_game repair; then
                problem "Hearthstone is still open. Nothing was repaired. Try again outside a match or quit Hearthstone and choose Repair in the Hearthstone Maccess app."
            elif ! repair_source_ready; then
                problem "$unavailable"
            else
                WAS_INSTALLED=yes RESTART_GAME=yes
                action_install && relaunch_game repair
                return 0
            fi
        fi
    fi
    back_to_game
}

# "check-from-game": Check for a newer version in the game's mod options
action_check_from_game() {
    lock_from_game || return 0
    log "checking for a newer version (from the game)"
    local installed answer notes=""
    installed="$(installed_version)"
    # This copy of the app already has a newer version than the installed one
    if update_available; then
        answer="$(dialog "This app has $TITLE $VERSION, and you have ${installed:-an older version}. Update now? Hearthstone closes, the update is installed, and Hearthstone starts again." "Not Now" "Update")"
        log "chose: $answer"
        if [ "$answer" = "Update" ]; then
            if quit_game; then
                WAS_INSTALLED=yes RESTART_GAME=yes
                action_install && relaunch_game
            else
                problem "Hearthstone didn't close, so the update isn't installed yet. Quit Hearthstone, then open the Hearthstone Maccess app and choose Update."
            fi
            return 0
        fi
        back_to_game
        return 0
    fi
    if ! update_checks_enabled; then
        dialog "$(update_off_reason)" "OK" >/dev/null
    elif release_fetch; then
        [ -n "$RELEASE_NOTES" ] && notes="

What's new:
$RELEASE_NOTES"
        answer="$(dialog "Hearthstone Maccess $RELEASE_VERSION is available. You have ${installed:-$VERSION}.$notes

Update now? It downloads the update, closes Hearthstone, installs it and starts Hearthstone again. It takes a minute or two." "Not Now" "Update")"
        log "chose: $answer"
        if [ "$answer" = "Update" ]; then
            # Back to the game only if it's still open (the download failed)
            action_online_update from-game
            back_to_game
            return 0
        fi
    elif [ -n "$RELEASE_VERSION" ]; then
        dialog "You have the newest version of Hearthstone Maccess (${installed:-$VERSION})." "OK" >/dev/null
    else
        dialog "Couldn't check for a newer version. Check your internet connection and try again." "OK" >/dev/null
    fi
    back_to_game
}

# Player request (30 November 2026): new releases install themselves while Hearthstone is closed. Only when the mod
# is installed, the game is closed, and Hearthstone.app and its game file are there (not while Battle.net is
# updating or repairing it).
auto_update_ok() {
    if [ -e "$ACC/no-auto-update" ] || [ -e "$ACC/no-update-check" ]; then
        log "automatic update: turned off"
        return 1
    fi
    if ! is_installed || [ -f "$DISABLED" ]; then
        log "automatic update: the mod isn't installed or is turned off"
        return 1
    fi
    if [ ! -d "$GAME_APP" ] || [ ! -f "$GAME_DLL" ]; then
        log "automatic update: Hearthstone.app or its game file isn't there"
        return 1
    fi
    if pgrep -f "$GAME_BINARY" >/dev/null 2>&1; then
        log "automatic update: Hearthstone is running"
        return 1
    fi
    return 0
}

action_auto_update() {
    local lock="$ACC/.auto-update-running"
    [ -d "$lock" ] && [ -n "$(find "$lock" -maxdepth 0 -mmin +30 2>/dev/null)" ] && rmdir "$lock" 2>/dev/null
    mkdir "$lock" 2>/dev/null || { log "automatic update: already running"; return 0; }
    trap 'rmdir "$ACC/.auto-update-running" 2>/dev/null' EXIT
    log "automatic update: checking"
    auto_update_ok || return 0
    # Downloaded earlier, but the game was started before it could be installed
    if update_available; then
        WAS_INSTALLED=yes
        action_install
        return 0
    fi
    update_checks_enabled || return 0
    if release_fetch; then
        action_online_update auto
    fi
}

# Standalone installer. The commands launched from F3 and the background helper
# deliberately bypass this menu, including its network check.
build_hash() {
    if [ -s "$1" ]; then
        shasum -a 256 "$1" 2>/dev/null | awk 'NR == 1 {print toupper($1)}'
    fi
}

# The helper can finish an update while a menu or confirmation is open. Never
# apply a choice to a different installation or switched download.
menu_still_current() {
    [ -n "${MENU_ACTIVE:-}" ] || return 0
    local installed=""
    if is_installed; then installed=yes; fi
    if [ "$installed" != "$WAS_INSTALLED" ] || [ "$(build_hash "$REWRITE/HearthstoneAccess.dll")" != "$KIT_HASH" ] ||
        { [ -n "$installed" ] && { [ "$(installed_name)" != "$CURRENT_NAME" ] || [ "$(build_hash "$LIVE_DLL")" != "$LIVE_HASH" ]; }; }; then
        dialog "The installed mod or this download changed while the menu was open. Reopen Hearthstone Maccess to check it again." "OK" >/dev/null
        MENU_ACTIVE=changed
        return 1
    fi
}

# Keep version ordering separate from identity. Two kits can have the same version
# yet carry different fixes. A rebuild can also change just the app or its helper.
different_installer() {
    [ "$APP" -ef "$INSTALLED_APP" ] && return 1
    ! cmp -s "$RES/app-info.sh" "$SAVED_RES/app-info.sh" ||
        { [ -f "$APP/Contents/_CodeSignature/CodeResources" ] &&
            ! cmp -s "$APP/Contents/_CodeSignature/CodeResources" "$INSTALLED_APP/Contents/_CodeSignature/CodeResources"; }
}

installation_state() {
    local state
    state="$(head -1 "$STATUS" 2>/dev/null)"
    if [ -f "$DISABLED" ]; then
        echo "The helper is turned off. Choose Repair."
    elif [ ! -s "$GAME_DLL" ]; then
        echo "Hearthstone's game file is missing. Let Battle.net finish updating."
    elif [ "$state" = updating ]; then
        echo "Preparing for a Hearthstone update."
    elif [ "$state" = deferred ]; then
        echo "Waiting for Hearthstone to close."
    elif [ "$state" = blocked ]; then
        echo "macOS blocked the background helper. Choose Repair."
    elif [ "$state" = game-updated ]; then
        echo "Hearthstone changed. Choose Repair."
    elif [ ! -s "$LIVE_DLL" ] || [ ! -s "$MOD_DIR/Assembly-CSharp.dll" ] ||
        [ ! -s "$LIVE/hooks.txt" ] || [ ! -x "$HELPER_EXE" ] || [ ! -f "$AGENT" ]; then
        echo "Installation incomplete. Choose Repair."
    elif ! cmp -s "$GAME_DLL" "$MOD_DIR/Assembly-CSharp.dll"; then
        echo "The mod isn't active. If the helper doesn't restore it, choose Repair."
    elif [ "${SKIPPED:-0}" -gt 0 ] || [ "${MISSING:-0}" -gt 0 ]; then
        echo "Some features may be unavailable. Check for updates."
    elif [ -z "$SKIPPED" ] || [ -z "$MISSING" ]; then
        echo "Game files match. Compatibility unconfirmed."
    elif [ "$state" = installed ]; then
        echo "Game files ready."
    else
        echo "Game files match. Helper status unconfirmed."
    fi
}

menu_status() {
    if [ -z "$WAS_INSTALLED" ]; then
        echo "Install $TITLE $VERSION, an unofficial screen reader mod. A background helper keeps the mod installed."
        return
    fi
    echo "${CURRENT_NAME:-Hearthstone Maccess} installed. $(installation_state)"
    if [ -n "$OTHER_BUILD" ]; then
        echo "Installed build ${LIVE_BUILD:-unknown}. This copy has build ${KIT_BUILD:-unknown}."
    elif [ -n "$OTHER_APP" ]; then
        echo "This copy has a different installer for the same mod build."
    elif installed_is_newer; then
        echo "This installer is older."
    elif update_available; then
        echo "This copy can update the mod to $VERSION."
    fi
}

read_local_status() {
    WAS_INSTALLED="" OTHER_BUILD="" OTHER_APP="" LIVE_HASH="" CURRENT_NAME="" SKIPPED="" MISSING=""
    is_installed || return 0
    WAS_INSTALLED=yes
    CURRENT_NAME="$(installed_name)"
    LIVE_HASH="$(build_hash "$LIVE_DLL")"
    LIVE_BUILD="${LIVE_HASH:0:8}"
    if [ "$(installed_label)" = "$TITLE $VERSION" ] && ! [ "$APP" -ef "$INSTALLED_APP" ]; then
        if [ -n "$KIT_HASH" ] && [ "$KIT_HASH" != "$LIVE_HASH" ]; then OTHER_BUILD=yes
        elif different_installer; then OTHER_APP=yes; fi
    fi
    SKIPPED="$(awk '/^skipped: / {n++} /^verified:/ {ok=1} END {if(ok || n) print n+0}' "$MOD_DIR/patched-from.out" 2>/dev/null)"
    MISSING="$(sed -n '1s/^missing \([0-9][0-9]*\)$/\1/p' "$LIVE/game-check.txt" 2>/dev/null)"
}

show_details() {
    local info auto=on helper
    info="Hearthstone $(game_build)
This installer $VERSION, mod build ${KIT_BUILD:-unknown}"
    if [ -n "$WAS_INSTALLED" ]; then
        helper="$(head -1 "$STATUS" 2>/dev/null)"
        info="$info
${CURRENT_NAME:-Version unknown} installed, mod build ${LIVE_BUILD:-unknown}
$(installation_state)
Background helper: ${helper:-unknown}
Skipped hooks: ${SKIPPED:-unknown}
Missing game references: ${MISSING:-unknown}"
    fi
    if ! update_checks_enabled; then
        auto="off. $(update_off_reason)"
    elif [ -e "$ACC/no-auto-update" ]; then
        auto="off. Manual checks are available."
    fi
    dialog "$info
Automatic updates: $auto
Game folder: $HS" "OK" >/dev/null
}

open_logs() {
    local item path
    local list=("Installer log")
    [ -f "$LIVE/HearthstoneAccess.log" ] && list+=("Mod log")
    [ -f "$ACC/keep-mod-installed.log" ] && list+=("Background helper log")
    [ -f "$LIVE/install.log" ] && list+=("Game file log")
    item="$(CANCEL_LABEL=Back choose "Open a log in TextEdit" "Installer log" "${list[@]}")"
    case "$item" in
        "Installer log") path="$LOG" ;;
        "Mod log") path="$LIVE/HearthstoneAccess.log" ;;
        "Background helper log") path="$ACC/keep-mod-installed.log" ;;
        "Game file log") path="$LIVE/install.log" ;;
        *) return ;;
    esac
    open -e "$path" && DOCUMENT_OPEN=yes
}

# A release found before the helper updated the mod may no longer be an upgrade.
newer_than_local() {
    local installed
    installed="$(installed_number)"
    version_newer "$1" "$VERSION" && { [ -z "$installed" ] || version_newer "$1" "$installed"; }
}

# Start once. Publish the result last, so the menu never reads partial release
# data. Use data files, never shell commands constructed from release notes.
start_menu_check() {
    [ -n "$MENU_WORK" ] && update_checks_enabled || return 0
    rm -f "$MENU_WORK/result"
    (
        # The menu can uninstall while the release check is in flight. Writing
        # to the open log cannot recreate it after a complete removal.
        log() { echo "$(date '+%Y-%m-%d %H:%M:%S') $*" >&3; }
        if installed_is_newer; then VERSION="$(installed_number)"; fi
        local result=failed
        if release_fetch; then
            result=newer
        elif [ -n "$RELEASE_VERSION" ]; then
            result=current
        fi
        [ -d "$MENU_WORK" ] || exit 0
        printf '%s\n' "$RELEASE_VERSION" > "$MENU_WORK/version"
        printf '%s\n' "$RELEASE_PAGE" > "$MENU_WORK/page"
        printf '%s\n' "$RELEASE_ASSETS" > "$MENU_WORK/assets"
        printf '%s\n' "$RELEASE_NOTES" > "$MENU_WORK/notes"
        echo "$result" > "$MENU_WORK/result"
        if [ "$result" = newer ] && [ -f "$MENU_WORK/visible" ] && newer_than_local "$RELEASE_VERSION" &&
            mkdir "$MENU_WORK/announced" 2>/dev/null; then
            say "Hearthstone Maccess $RELEASE_VERSION is available. Choose Check for updates."
        fi
    ) </dev/null >/dev/null 2>&1 3>>"$LOG" &
    CHECK_PID=$!
}

# Only an explicit check or the first Install choice can wait for the network.
read_menu_check() {
    RELEASE_VERSION="" RELEASE_NOTES="" RELEASE_ASSETS="" RELEASE_PAGE=""
    update_checks_enabled || return 1
    if [ -z "$MENU_WORK" ]; then
        release_fetch && newer_than_local "$RELEASE_VERSION"
        return
    fi
    if [ ! -s "$MENU_WORK/result" ] && [ -n "$CHECK_PID" ]; then
        begin_progress "Checking for updates."
        wait "$CHECK_PID" 2>/dev/null
        end_progress
    fi
    RELEASE_VERSION="$(cat "$MENU_WORK/version" 2>/dev/null)"
    RELEASE_PAGE="$(cat "$MENU_WORK/page" 2>/dev/null)"
    RELEASE_ASSETS="$(cat "$MENU_WORK/assets" 2>/dev/null)"
    RELEASE_NOTES="$(cat "$MENU_WORK/notes" 2>/dev/null)"
    [ "$(cat "$MENU_WORK/result" 2>/dev/null)" = newer ] && newer_than_local "$RELEASE_VERSION"
}

# A downloaded installer must not quietly replace a working build on Repair.
# If it differs, use the app saved by the original installation. Its 'update'
# entry point reinstalls its bundled files without a download, even on older kits.
action_repair() {
    local saved="$SAVED_RES/rewrite" version
    version="$(installed_version)"
    menu_still_current || return 1
    if [ "$version" = "$VERSION" ] && [ -z "$OTHER_BUILD" ] &&
        { [ ! -s "$LIVE_DLL" ] || cmp -s "$REWRITE/HearthstoneAccess.dll" "$LIVE_DLL"; }; then
        if [ -n "$OTHER_APP" ]; then
            [ "$(dialog "Repair build $LIVE_BUILD and replace its installer with this copy? Your settings are kept." "Repair" "Cancel")" = Repair ] || return 1
        fi
        action_install
    else
        ensure_game_closed || return 1
        menu_still_current || return 1
        if [ -n "$version" ] && [ "$(cat "$saved/VERSION" 2>/dev/null)" = "$version" ] &&
            [ -s "$saved/HearthstoneAccess.dll" ] && [ -s "$saved/hooks.txt" ] &&
            { [ ! -s "$LIVE_DLL" ] || cmp -s "$saved/HearthstoneAccess.dll" "$LIVE_DLL"; } &&
            codesign --verify --strict "$INSTALLED_APP" >>"$LOG" 2>&1; then
            open -n "$INSTALLED_APP" --args update
            return
        fi
        problem "The saved app doesn't match the installed mod. Open a matching download or choose another build to install."
        return 1
    fi
}

offer_download() {
    local notes="" answer
    [ -n "$RELEASE_NOTES" ] && notes="

What's new
$RELEASE_NOTES"
    if [ -z "$WAS_INSTALLED" ]; then
        answer="$(dialog "Hearthstone Maccess $RELEASE_VERSION is available. This download has $VERSION.$notes

Which version would you like to install?" "Cancel" "Install This Version" "Download Newer")"
        case "$answer" in
            "Download Newer") action_online_update fresh ;;
            "Install This Version") action_install ;;
            *) return 1 ;;
        esac
    else
        answer="$(dialog "Hearthstone Maccess $RELEASE_VERSION is available. You have $(installed_version).$notes

Download and install it now? Hearthstone needs to be closed first." "Cancel" "Update")"
        [ "$answer" = "Update" ] && action_online_update
    fi
}

action_check() {
    if ! update_checks_enabled; then
        dialog "$(update_off_reason)" "OK" >/dev/null
    else
        # Share an in-flight request. A later manual retry always makes a fresh request.
        if [ -n "$MENU_WORK" ] && [ -s "$MENU_WORK/result" ]; then start_menu_check; fi
        if read_menu_check; then
            offer_download
            return
        elif [ -n "$RELEASE_VERSION" ]; then
            dialog "No newer release is available. The latest release is $RELEASE_VERSION." "OK" >/dev/null
        else
            dialog "Couldn't check for updates. Check your internet connection and try again." "OK" >/dev/null
        fi
    fi
    return 1
}

main_menu() {
    local LIVE="$ACC/HearthstoneAccess" SAVED_RES="$INSTALLED_APP/Contents/Resources"
    local LIVE_DLL="$LIVE/HearthstoneAccess.dll" KIT_HASH KIT_BUILD choice previous="" prompt result
    local DOCUMENT_OPEN="" WAS_INSTALLED="" OTHER_BUILD="" OTHER_APP="" LIVE_HASH LIVE_BUILD CURRENT_NAME MISSING SKIPPED
    local items MENU_ACTIVE=yes
    KIT_HASH="$(build_hash "$REWRITE/HearthstoneAccess.dll")"
    KIT_BUILD="${KIT_HASH:0:8}"
    MENU_WORK="$(mktemp -d "${TMPDIR:-/tmp}/maccess-menu.XXXXXX")" || MENU_WORK=""
    trap 'end_progress; if [ -n "$MENU_WORK" ]; then rm -rf "$MENU_WORK"; fi' EXIT
    start_menu_check
    while [ "$MENU_ACTIVE" = yes ]; do
        read_local_status
        prompt="$(menu_status)"
        result=""
        if [ -n "$MENU_WORK" ]; then
            touch "$MENU_WORK/visible"
            result="$(cat "$MENU_WORK/result" 2>/dev/null)"
            if [ "$result" = newer ] && ! newer_than_local "$(cat "$MENU_WORK/version")"; then result=current; fi
        fi
        if [ -z "$WAS_INSTALLED" ]; then
            items=("$ITEM_INSTALL")
        else
            items=("$ITEM_REPAIR")
            if update_available || [ "$result" = newer ]; then
                items=("$ITEM_UPDATE" "$ITEM_REPAIR")
            fi
            if [ -n "$OTHER_BUILD" ]; then items+=("$ITEM_BUILD"); fi
        fi
        if [ "$result" = newer ] && mkdir "$MENU_WORK/announced" 2>/dev/null; then
            prompt="$prompt
Hearthstone Maccess $(cat "$MENU_WORK/version") is available."
        fi
        items+=("$ITEM_CHECK")
        [ -z "$WAS_INSTALLED" ] || items+=("$ITEM_PHRASES")
        items+=("$ITEM_DETAILS" "$ITEM_LOGS" "$ITEM_README")
        if [ -n "$WAS_INSTALLED" ]; then
            items+=("$ITEM_REMOVE")
        elif maccess_has_data; then
            items+=("$ITEM_REMAINS")
        fi
        items+=("$ITEM_QUIT")
        choice="$(choose "$prompt" "${previous:-${items[0]}}" "${items[@]}")"
        DOCUMENT_OPEN=""
        [ -z "$MENU_WORK" ] || rm -f "$MENU_WORK/visible"
        log "chose: ${choice:-quit}"
        previous="$choice"
        case "$choice" in
            "$ITEM_INSTALL")
                if is_installed; then continue; fi
                if read_menu_check; then offer_download && return 0
                else action_install && return 0; fi ;;
            "$ITEM_REPAIR") action_repair && return 0 ;;
            "$ITEM_BUILD")
                if [ -n "$OTHER_BUILD" ] && ! installed_is_newer &&
                    [ "$(dialog "Replace installed build ${LIVE_BUILD:-unknown} with this copy of $TITLE $VERSION, build ${KIT_BUILD:-unknown}? Your settings are kept." "Install" "Cancel")" = Install ]; then
                    action_install && return 0
                fi ;;
            "$ITEM_UPDATE")
                if update_available; then
                    if [ "$(dialog "Update $CURRENT_NAME to $VERSION? Your settings are kept." "Update" "Cancel")" = Update ]; then
                        action_install && return 0
                    fi
                elif read_menu_check; then
                    offer_download && return 0
                fi ;;
            "$ITEM_CHECK") action_check && return 0 ;;
            "$ITEM_PHRASES") action_phrases ;;
            "$ITEM_DETAILS") show_details ;;
            "$ITEM_LOGS") open_logs ;;
            "$ITEM_README") open -e "$RES/README.txt" && DOCUMENT_OPEN=yes ;;
            "$ITEM_REMOVE") action_remove && return 0 ;;
            "$ITEM_REMAINS") action_remove remaining && return 0 ;;
            *) return 0 ;;
        esac
    done
    return 0
}

main() {
    open_log
    if [ ! -d "$GAME_APP" ]; then
        if [ "${1:-}" = auto-update ] || { [ "${1:-}" = update ] && [ "${2:-}" = auto ]; }; then
            log "automatic update skipped: Hearthstone wasn't found"
            return 0
        fi
        if [ "$#" = 0 ] && { is_installed || maccess_has_data; }; then
            action_remove remaining
            return 0
        fi
        dialog "Hearthstone wasn't found in your Applications folder. Install it with Battle.net first, then open Hearthstone Maccess again." "OK" >/dev/null
        return 0
    fi

    # "phrases": opened from the mod options in the game, straight into the message editor, then back to the game
    if [ "${1:-}" = "phrases" ]; then
        log "chose: message editor (from the game)"
        action_phrases
        pgrep -f "$GAME_BINARY" >/dev/null 2>&1 && open "$GAME_APP" >/dev/null 2>&1
        return 0
    fi

    # "auto-update": started by the background helper while Hearthstone is closed (keep-mod-installed.sh
    # auto_update), after it found a newer release. Downloads it and installs it with no dialogs.
    if [ "${1:-}" = "auto-update" ]; then
        AUTO=yes
        action_auto_update
        return 0
    fi

    # "update": opened by an older copy of this app after it downloaded this one
    if [ "${1:-}" = "update" ]; then
        log "chose: update (after downloading this version)${2:+ ($2)}"
        WAS_INSTALLED=yes
        if [ "${2:-}" = "fresh" ]; then
            # A first install: an older download found this newer version before installing
            WAS_INSTALLED=""
            action_install
        elif [ "${2:-}" = "auto" ]; then
            AUTO=yes
            auto_update_ok && action_install
        elif [ "${2:-}" = "restart" ]; then
            # From the game's mod options: Hearthstone was closed for this and starts again afterwards
            RESTART_GAME=yes
            action_install && relaunch_game
        else
            action_install
        fi
        return 0
    fi

    # From the game's mod options
    if [ "${1:-}" = "repair-from-game" ]; then
        action_repair_from_game
        return 0
    fi
    if [ "${1:-}" = "check-from-game" ]; then
        action_check_from_game
        return 0
    fi

    main_menu
}

main "$@"
