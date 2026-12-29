#!/bin/bash
# Sourced by the Mac installer and the optional Glacier packaging adapter.
# Their callers handle confirmation. Keep this compatible with macOS Bash 3.2.

maccess_settings=(macos-{speech,speech-rate,voice,voice-rate,voice-pitch,voice-volume,zone-names,tips,phrases,friends-order}.txt
    disable-mercenaries.txt no-auto-update no-update-check)

maccess_phrase_set() {
    [ -f "$1" ] && [ ! -L "$1" ] && maccess_parent_ok "$1" &&
        head -2 "$1" | grep -Eq '^# (Set: |Wording for Hearthstone (Maccess|Access) messages)'
}

maccess_has_data() {
    local f
    for f in "${maccess_settings[@]}"; do [ ! -f "$ACC/$f" ] || return 0; done
    for f in "$ACC"/phrase-sets/*.txt; do maccess_phrase_set "$f" && return 0; done
    for f in "$ACC"/{glacier.txt,keep-mod-installed.log,"Hearthstone Maccess.app","Hearthstone Access.app",.rewrite-staging/hsa-rewrite.sh} \
        "$ACC"/HearthstoneAccess/{classic-options.txt,verbose-log.txt,HearthstoneAccess.dll,install.log,HearthstoneAccess.log,saved-mod/Assembly-CSharp.dll} \
        "$ACC"/HearthstoneAccess/clean/*.dll "$ACC/backup/Assembly-CSharp.original.dll" \
        "$ACC"/_to_delete/Hearthstone\ {Access,Maccess}\ {"(before Glacier)","(before the update)","(the old name)"}.app \
        "$ACC"/_to_delete/Hearthstone*" before "*/HearthstoneAccess/HearthstoneAccess.dll \
        "$ACC"/.app-update*/"Hearthstone Access/README.txt"; do
        [ -e "$f" ] && return 0
    done
    return 1
}

# Never follow a directory link while cleaning a shared game folder. A file
# link can itself be removed without touching its destination.
maccess_parent_ok() {
    local dir="${1%/*}"
    while [ "$dir" != "$HS" ] && [ "$dir" != "$HOME" ]; do
        [[ "$dir" = /* ]] && [ ! -L "$dir" ] || return 1
        dir="${dir%/*}"
    done
}

maccess_files() {
    local f
    for f in "$@"; do
        [ -f "$f" ] || [ -L "$f" ] || continue
        if ! maccess_parent_ok "$f" || ! rm -f "$f"; then
            echo "Could not remove $f." >&2
            cleanup_failed=yes
        fi
    done
}

# A directory can also contain the player's files. Drop it only if empty.
maccess_empty_dirs() {
    local d
    for d in "$@"; do
        [ -d "$d" ] && [ ! -L "$d" ] && maccess_parent_ok "$d" || continue
        rmdir "$d" 2>/dev/null || :
    done
}

maccess_bundle() {
    local app="$1" id
    if [ -L "$app" ]; then
        maccess_files "$app"
    elif [ -d "$app" ] && maccess_parent_ok "$app" && [ -f "$app/Contents/Info.plist" ]; then
        id="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$app/Contents/Info.plist" 2>/dev/null)"
        case "$id" in
            local.hearthstoneaccess.macport|local.hearthstoneaccess.keepmod) rm -rf "$app" || cleanup_failed=yes ;;
        esac
    fi
}

# Apply the same file list to a saved Maccess installation. Never recursively
# remove Accessibility, _to_delete, a snapshot or the shared Sounds folder.
maccess_clean_tree() {
    local root="$1" depth="$2" live="$1/HearthstoneAccess" f d name
    local archive="$root/_to_delete"
    maccess_files "$live"/{HearthstoneAccess.dll,hooks.txt,VERSION,hsa-patcher,hsa-patcher-x64,hsa-rewrite.sh,patcher-id.txt,update-report.txt,game-check.txt} \
        "$live"/staging/{Assembly-CSharp.dll,HearthstoneAccess.dll,hooks-all.txt,patch.out,refcheck.out} \
        "$live"/staging/refs/{Assembly-CSharp.dll,HearthstoneAccess.dll} \
        "$root"/mod/{Assembly-CSharp.dll,Assembly-CSharp.dll.md5,installed-from.txt,previous-mods.txt,patched-from.txt,patched-from.out} \
        "$root"/{glacier.txt,keep-mod-installed.sh,speak.sh,update.sh,.helper-status,.helper-status.new,.helper-request,.helper-last-warning} \
        "$root"/{.mod-installed-stamp,.update-repo,.update-announced,.update-last-check,.auto-update-last-check,.quit-game-request,.hsa-patcher-check}
    for d in "$live"/Strings/*; do
        maccess_files "$d/ACCESSIBILITY.txt"
        maccess_empty_dirs "$d"
    done
    maccess_bundle "$root/Hearthstone Access Helper.app"
    maccess_empty_dirs "$root/mod" "$live/Strings" "$live/staging/refs" "$live/staging"
    [ "$mode" = complete ] || return 0

    for name in "${maccess_settings[@]}"; do maccess_files "$root/$name"; done
    for f in "$root"/phrase-sets/*.txt; do maccess_phrase_set "$f" && maccess_files "$f"; done
    maccess_files "$root"/{.game-build,.helper-disabled,.keep-mod-installed.sh.new,.speak.sh.new,.update.sh.new} \
        "$root"/keep-mod-installed.log{,.old} "$root"/Hearthstone\ {Access,Maccess}\ app.log \
        "$live"/{classic-options.txt,verbose-log.txt,app.log,install.log,install.log.1,HearthstoneAccess.log,HearthstoneAccess.log.1,keep-mod-installed.before-rewrite.sh} \
        "$live/HearthstoneAccess (older version).log" "$live"/saved-mod/{Assembly-CSharp.dll,installed-from.txt}
    for f in "$live"/clean/*.dll; do
        if [[ ${f##*/} =~ ^[[:xdigit:]]{32}\.dll$ ]] && [ -f "$f" ] && [ ! -L "$f" ] && maccess_parent_ok "$f" &&
            [ "$(md5 -q "$f").dll" = "${f##*/}" ]; then
            maccess_files "$f"
        fi
    done
    # An interrupted install can leave its kit behind before it starts the helper.
    d="$root/.rewrite-staging"
    if [ -f "$d/hsa-rewrite.sh" ] && [ ! -L "$d" ]; then
        maccess_files "$d"/{HearthstoneAccess.dll,hooks.txt,VERSION,hsa-patcher,hsa-patcher-x64,hsa-rewrite.sh,patcher-id.txt,rewrite-messages.txt}
        for f in "$d"/Strings/*; do maccess_files "$f/ACCESSIBILITY.txt"; maccess_empty_dirs "$f"; done
        maccess_files "$d"/Sounds/BATTLEGROUNDS_{DUOS_PING_{CHECK,CROSS,QUESTION,WARP},HOVER_{,TEAMMATES_}{PAIR,TRIPLE}_CANDIDATE}.wav
        maccess_empty_dirs "$d/Sounds" "$d/Strings" "$d"
    fi
    for d in "$root"/.app-update*; do
        [[ ${d##*/} =~ ^\.app-update(\ ?[0-9]+)?$ ]] || continue
        # These old staging folders may also contain a user's game archive.
        maccess_files "$d/Hearthstone Access/README.txt"
        maccess_empty_dirs "$d/Hearthstone Access" "$d"
    done
    for d in "$root"/Hearthstone\ {Access,Maccess}.app{,.new}; do maccess_bundle "$d"; done
    maccess_bundle "$root/.helper-staging/Hearthstone Access Helper.app"
    for name in Maccess Access; do
        d="$root/.update-download/main/unpacked/Hearthstone $name for Mac"
        maccess_bundle "$d/Hearthstone $name.app"
        maccess_files "$d"/{README.txt,Quick-Install.txt,changelog.txt,installation.html,key-bindings.html,features.html} \
            "$root/.update-download/main/Hearthstone-$name-for-Mac.zip"
        maccess_empty_dirs "$d"
    done
    maccess_files "$root/.update-download/main/sums.txt"
    maccess_empty_dirs "$root/.helper-staging" "$root/.update-download/main/unpacked" "$root/.update-download/main" "$root/.update-download"
    maccess_empty_dirs "$live/clean" "$live/saved-mod" "$root/phrase-sets"
    if [ "$depth" = archive ]; then
        maccess_files "$root/ACCESSIBILITY.txt" "$root/com.hearthstoneaccess.keepmod.plist"
    else
        for d in "$archive"/Hearthstone\ {Maccess,Access}*" before "*; do
            [ -d "$d" ] && [ ! -L "$d" ] && [ -d "$d/HearthstoneAccess" ] || continue
            [ -f "$d/HearthstoneAccess/HearthstoneAccess.dll" ] || [ -f "$d/HearthstoneAccess/classic-options.txt" ] || continue
            maccess_clean_tree "$d" archive
            maccess_empty_dirs "$d/HearthstoneAccess" "$d"
        done
        for d in "$archive"/Hearthstone\ {Access,Maccess}\ {"(before Glacier)","(before the update)","(the old name)"}.app; do maccess_bundle "$d"; done
        maccess_empty_dirs "$archive"
    fi
    # Keep recovery files when something earlier failed.
    if [ -z "$cleanup_failed" ]; then
        maccess_files "$root"/backup/Assembly-CSharp.original.dll{,.md5}
        maccess_empty_dirs "$root/backup"
    fi
}

maccess_restore() {
    local patcher="$REWRITE/hsa-patcher" before saved identity reply
    if [ "$(uname -m)" = x86_64 ]; then patcher="$REWRITE/hsa-patcher-x64"; fi
    if [ ! -e "$GAME_DLL" ]; then
        [ ! -d "$HS/Hearthstone.app" ]
        return
    fi
    export HSA_MANAGED="${GAME_DLL%/*}"
    before="$("$patcher" inspect "$GAME_DLL" 2>/dev/null)" || return 1
    if [ "${before%%$'\n'*}" = clean ]; then
        expected="$(echo "$before" | sed -n 's/^md5: //p')"
    else
        is_known_mod "$(md5 -q "$GAME_DLL")" && [ -f "$BACKUP" ] || return 1
        saved="$("$patcher" inspect "$BACKUP" 2>/dev/null)" || return 1
        [ "${saved%%$'\n'*}" = clean ] || return 1
        identity="$(echo "$before" | sed -n 's/^mvid: //p')"
        [ -n "$identity" ] && [ "$identity" = "$(echo "$saved" | sed -n 's/^mvid: //p')" ] || return 1
        expected="$(echo "$saved" | sed -n 's/^md5: //p')"
        [ -n "$expected" ] && [ "$expected" = "$(md5 -q "$BACKUP")" ] || return 1
        if [ -f "$BACKUP.md5" ]; then [ "$expected" = "$(cat "$BACKUP.md5")" ] || return 1; fi
        # Prefer the installed helper, which can have launcher-specific fixes.
        if [ ! -f "$AGENT" ] || [ ! -f "$ACC/keep-mod-installed.sh" ] || ! launchctl print "$DOMAIN/$LABEL" >/dev/null 2>&1; then
            install_helper || return 1
        fi
        reply="$(run_helper restore)" || { rm -f "$REQUEST"; return 1; }
        log "helper: $reply"
        # launchd can replace 'restored' with 'disabled' before the reply is read.
        case "${reply%% *}" in restored|disabled) ;; *) return 1 ;; esac
    fi
    [ -n "$expected" ] && [ "$(md5 -q "$GAME_DLL")" = "$expected" ]
}

# A subshell keeps the removal lock and its EXIT trap independent of the menu.
maccess_uninstall() (
    local mode="$1" live="$ACC/HearthstoneAccess" cleanup_failed="" f i original_agent expected="" was_paused=""
    case "$mode" in keep|complete) ;; *) return 1 ;; esac
    if [[ "$HS" != /* || "$HS" = / || "$ACC" != "$HS/Accessibility" || "$HOME" != /* || "$HOME" = / ]]; then return 1; fi
    maccess_parent_ok "$GAME_DLL" || { echo "Hearthstone's game folder is linked. Check its location." >&2; return 1; }
    for f in "$HS" "$ACC" "$live" "$ACC/_to_delete" "$MOD_DIR" "$ACC/backup" "$BACKUP" "$AGENT" "$HELPER_APP" "$GAME_DLL" \
        "$ACC"/{.keep-mod-installed.sh.new,.update.sh.new,.speak.sh.new,.update-repo,.helper-status.new,keep-mod-installed.log,keep-mod-installed.sh,speak.sh,update.sh} \
        "$STATUS" "$REQUEST" "$DISABLED" "$HOME/Library" "$HOME/Library/LaunchAgents" "$HOME/Library/Logs"; do
        if [ -L "$f" ]; then echo "Cannot uninstall through a linked path. Check $f." >&2; return 1; fi
    done
    if [ -f "$AGENT" ]; then
        original_agent="$(/usr/libexec/PlistBuddy -c 'Print :ProgramArguments:0' "$AGENT" 2>/dev/null)" || return 1
        if [ "$original_agent" != "$HELPER_APP/Contents/MacOS/HearthstoneAccessHelper" ]; then
            echo "The background helper belongs to a different installation." >&2
            return 1
        fi
    fi
    # A helper that died during an update leaves a pid. Never take over a live lock.
    local lock="$live/.updating" owner
    if [ -d "$lock" ] && [ ! -L "$lock" ] && [ -f "$lock/pid" ] && [ ! -L "$lock/pid" ]; then
        owner="$(cat "$lock/pid")"
        if [[ "$owner" =~ ^[1-9][0-9]*$ ]] && ! kill -0 "$owner" 2>/dev/null; then
            rm -f "$lock/pid" && rmdir "$lock" 2>/dev/null
        fi
    fi
    if [ -d "$ACC/.auto-update-running" ] || [ -d "$ACC/.update-check-running" ] ||
        ! mkdir -p "$live" || ! mkdir "$live/.updating" 2>/dev/null; then
        echo "Could not start removal. Wait for any update to finish and try again." >&2
        return 1
    fi
    trap 'rmdir "$live/.updating" 2>/dev/null; maccess_empty_dirs "$live" "$ACC"' EXIT
    [ ! -e "$DISABLED" ] || was_paused=yes
    if ! maccess_restore; then
        [ -n "$was_paused" ] || rm -f "$DISABLED"
        echo "Could not verify Hearthstone’s original game file. Your recovery files were kept. Quit Hearthstone and try Repair before uninstalling again." >&2
        return 1
    fi
    launchctl bootout "$DOMAIN/$LABEL" >/dev/null 2>&1 || :
    for i in {1..20}; do
        launchctl print "$DOMAIN/$LABEL" >/dev/null 2>&1 || break
        sleep 0.1
    done
    if launchctl print "$DOMAIN/$LABEL" >/dev/null 2>&1; then
        echo "Could not stop the background helper. Your recovery files were kept." >&2
        return 1
    fi
    if { [ -n "$expected" ] && [ "$(md5 -q "$GAME_DLL")" != "$expected" ]; } ||
        { [ -z "$expected" ] && [ -e "$GAME_DLL" ]; }; then
        echo "The game changed during removal. Wait for Battle.net to finish before trying again." >&2
        return 1
    fi
    rm -f "$AGENT" || return 1
    local catalog="$HS/Strings/enUS/ACCESSIBILITY.txt"
    if cmp -s "$catalog" "$live/Strings/enUS/ACCESSIBILITY.txt" || cmp -s "$catalog" "$REWRITE/Strings/enUS/ACCESSIBILITY.txt"; then
        maccess_files "$catalog"
    fi
    for f in "$ACC"/Sounds/BATTLEGROUNDS_{DUOS_PING_{CHECK,CROSS,QUESTION,WARP},HOVER_{,TEAMMATES_}{PAIR,TRIPLE}_CANDIDATE}.wav; do
        if cmp -s "$f" "$REWRITE/Sounds/${f##*/}"; then maccess_files "$f"; fi
    done
    maccess_empty_dirs "$ACC/Sounds"
    maccess_clean_tree "$ACC" live
    maccess_files "$DISABLED"
    if [ "$mode" = complete ] && [ -z "$cleanup_failed" ]; then
        maccess_files "$HOME/Library/Logs/Hearthstone "{Access,Maccess}{," (older)"}.log "$HOME/Library/Caches/HearthstoneAccessMac/result.txt"
        maccess_empty_dirs "$HOME/Library/Caches/HearthstoneAccessMac"
    fi
    if [ -n "$cleanup_failed" ]; then
        echo "Hearthstone is restored. Some Maccess files could not be removed. Reopen the installer to try again." >&2
        return 1
    fi
    return 0
)
