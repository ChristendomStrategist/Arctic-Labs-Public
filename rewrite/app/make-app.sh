#!/bin/bash
# Builds the Mac apps of Hearthstone Maccess, on a Mac. Run ../build.sh first.
#
#   make-app.sh main         Hearthstone Maccess: installs the mod (rewrite/dist/HearthstoneAccessRewrite)
#   make-app.sh all          the app
#   make-app.sh release      the app, then the files to upload as a GitHub release (rewrite/dist/release)
#
# Each app: the launcher stub (both Mac architectures), its scripts and payload, signed ad hoc, zipped with its read
# me into rewrite/dist/app/NAME.zip. There's one build for everyone.
# Keep the original helper name and bundle ID for existing LaunchAgents. The main app's identifier
# (local.hearthstoneaccess.macport) also stays the same for older updaters.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
REWRITE="$(cd "$HERE/.." && pwd)"
ROOT="$(cd "$REWRITE/.." && pwd)"
OUT="$REWRITE/dist/app"

HELPER_ID="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$HERE/src/helper/Info.plist")"
PACKAGE="$REWRITE/dist/HearthstoneAccessRewrite"
# The mod's version (Mod/Entry.cs, through ../build.sh). As a number too, for macOS: 370200 for 37.2, 370202 for 37.2.2
VERSION="$(cat "$PACKAGE/VERSION")"
BUILD_NUMBER="$(echo "$VERSION" | awk -F. '{ printf "%d%02d%02d", $1, $2, $3 }')"
# The GitHub repository ("owner/name") the apps check for newer versions (src/update.sh); in update-repo.txt
UPDATE_REPO="${HSA_UPDATE_REPO:-}"; [ -n "$UPDATE_REPO" ] || UPDATE_REPO="$(tr -d ' \n' 2>/dev/null < "$HERE/update-repo.txt" || true)"

# new_bundle FOLDER NAME ID: an empty app with the launcher and Info.plist
new_bundle() {
    local folder="$1" name="$2" id="$3" app="$1/$2.app"
    rm -rf "$folder"
    mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
    local arch
    for arch in x86_64 arm64; do
        xcrun clang -target $arch-apple-macos11.0 -O2 -nostdinc -fno-builtin -fno-stack-protector -fno-common \
            -Wall -Wextra -Werror -c "$HERE/stub/stub.c" -o "$folder/stub-$arch.o"
        xcrun clang -target $arch-apple-macos11.0 -isysroot "$(xcrun --show-sdk-path)" -o "$folder/stub-$arch" "$folder/stub-$arch.o"
    done
    lipo -create "$folder/stub-x86_64" "$folder/stub-arm64" -output "$app/Contents/MacOS/HearthstoneAccess"
    rm -f "$folder"/stub-*
    cat > "$app/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
	<key>CFBundleDevelopmentRegion</key>
	<string>en</string>
	<key>CFBundleDisplayName</key>
	<string>$name</string>
	<key>CFBundleExecutable</key>
	<string>HearthstoneAccess</string>
	<key>CFBundleIdentifier</key>
	<string>$id</string>
	<key>CFBundleInfoDictionaryVersion</key>
	<string>6.0</string>
	<key>CFBundleName</key>
	<string>$name</string>
	<key>CFBundlePackageType</key>
	<string>APPL</string>
	<key>CFBundleShortVersionString</key>
	<string>$VERSION</string>
	<key>CFBundleVersion</key>
	<string>$BUILD_NUMBER</string>
	<key>LSMinimumSystemVersion</key>
	<string>11.0</string>
	<key>NSHumanReadableCopyright</key>
	<string>Unofficial version of Hearthstone Access. Not made or supported by Blizzard Entertainment or the Hearthstone Access team.</string>
	<key>LSUIElement</key>
	<true/>
</dict>
</plist>
EOF
    printf 'APPL????' > "$app/Contents/PkgInfo"
}

sign_bundle() {
    local app="$1" id="$2"
    find "$app" -type d -exec chmod 755 {} +
    xattr -cr "$app"
    codesign --force --sign - --identifier "$id" "$app"
    codesign --verify --strict "$app"
}

# Both apps use stub.c. Copy its universal executable before signing either app.
# The fixed helper plist keeps the main app's version out of the helper signature.
build_helper() {
    local launcher="$1" archive="$2" folder="$OUT/helper"
    local app="$folder/Hearthstone Access Helper.app"
    rm -rf "$folder"
    mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
    install -m 755 "$launcher" "$app/Contents/MacOS/HearthstoneAccessHelper"
    install -m 644 "$HERE/src/helper/Info.plist" "$app/Contents/Info.plist"
    install -m 644 "$HERE/src/helper/launch.sh" "$app/Contents/Resources/launch.sh"
    printf 'APPL????' > "$app/Contents/PkgInfo"
    sign_bundle "$app" "$HELPER_ID"
    # The installer expects one app in a tar without host names, timestamps or extended attributes.
    python3 -I - "$app" "$archive" <<'PY'
from pathlib import Path
import sys, tarfile

def portable(entry):
    if not (entry.isdir() or entry.isfile()):
        raise ValueError(entry.name)
    entry.uid = entry.gid = entry.mtime = 0
    entry.uname = entry.gname = ""
    return entry

app = Path(sys.argv[1])
with tarfile.open(sys.argv[2], "w", format=tarfile.USTAR_FORMAT) as archive:
    archive.add(app, arcname=app.name, filter=portable)
PY
}

# finish_bundle FOLDER NAME ID ZIPNAME README [EXTRA_FILE...]: signs, checks and zips
finish_bundle() {
    local folder="$1" name="$2" id="$3" zipname="$4" readme="$5"
    shift 5
    local app="$folder/$name.app"
    sign_bundle "$app" "$id"
    local zipdir="$folder/zip/$zipname"
    mkdir -p "$zipdir"
    ditto "$app" "$zipdir/$name.app"
    cp "$readme" "$zipdir/README.txt"
    local extra
    for extra in "$@"; do cp "$extra" "$zipdir/"; done
    local zip="$OUT/$zipname.zip"
    rm -f "$zip"
    (cd "$folder/zip" && ditto -c -k --norsrc --noextattr --noqtn --keepParent "$zipname" "$zip")
    # No macOS metadata files (._*) in the zip
    # Read the complete stream. With pipefail, grep -q can make unzip exit
    # with SIGPIPE and turn a detected match into a successful package.
    if unzip -l "$zip" | grep -F '/._' >/dev/null; then echo "Metadata files in $zip!"; exit 1; fi
    # Nothing from this Mac's home folder (the user's name) in anything shared
    if unzip -p "$zip" | grep -aF -- "$HOME" >/dev/null; then echo "The home folder path is in $zip!"; exit 1; fi
    echo "built $zip"
}

build_main() {
    local name="Hearthstone Maccess" id="local.hearthstoneaccess.macport" folder="$OUT/main"
    [ -f "$PACKAGE/HearthstoneAccess.dll" ] || { echo "No package in $PACKAGE: run ../build.sh first."; exit 1; }
    cmp -s "$REWRITE/Mod/hooks.txt" "$PACKAGE/hooks.txt" || { echo "The hook list changed. Run ./build.sh again."; exit 1; }
    new_bundle "$folder" "$name" "$id"
    local res="$folder/$name.app/Contents/Resources"
    install -m 755 "$HERE/src/main/launch.sh" "$HERE/src/main/keep-mod-installed.sh" "$res/"
    install -m 644 "$HERE/src/main/uninstall.sh" "$res/"
    install -m 644 "$HERE/src/update.sh" "$res/update.sh"
    install -m 644 "$HERE/src/speak.sh" "$res/speak.sh"
    install -m 644 "$HERE/src/main/phrases.js" "$res/phrases.js"
    build_helper "$folder/$name.app/Contents/MacOS/HearthstoneAccess" "$res/helper.tar"
    python3 -I "$REWRITE/tools/make-docs.py" "$OUT/docs"
    local catalog="$PACKAGE/Strings/enUS/ACCESSIBILITY.txt"
    # With the mod's own messages (build.sh lists them), the Mac's: the editor lists every message the mod says
    [ -f "$PACKAGE/rewrite-messages.txt" ] || { echo "No rewrite-messages.txt in $PACKAGE: run ../build.sh again."; exit 1; }
    python3 "$HERE/make-phrases-catalog.py" "$catalog" "$res/phrases-catalog.json" "$PACKAGE/rewrite-messages.txt" mac >/dev/null
    python3 "$HERE/make-short-set.py" "$catalog" "$res/short-phrases.txt" >/dev/null
    sed -e "s|@VERSION@|$VERSION|g; s|@REPO@|${UPDATE_REPO:-OWNER/REPOSITORY}|g" "$HERE/src/README.txt" > "$res/README.txt"
    # The player-facing changelog
    python3 "$HERE/public-changelog.py" "$ROOT/changelog.md" "Hearthstone Maccess $VERSION" "$res/changelog.txt"
    # Package only the runtime files. A reused build directory can contain unrelated files.
    local kit="$res/rewrite" translation locale cue
    mkdir -p "$kit/Sounds" "$kit/Strings"
    cp "$PACKAGE"/{VERSION,HearthstoneAccess.dll,hooks.txt,hsa-patcher,hsa-patcher-x64,hsa-rewrite.sh,patcher-id.txt} "$kit/"
    for translation in "$PACKAGE"/Strings/*/ACCESSIBILITY.txt; do
        locale="${translation%/*}"
        locale="${locale##*/}"
        mkdir -p "$kit/Strings/$locale"
        cp "$translation" "$kit/Strings/$locale/"
    done
    for cue in BATTLEGROUNDS_{DUOS_PING_{CHECK,CROSS,QUESTION,WARP},HOVER_{,TEAMMATES_}{PAIR,TRIPLE}_CANDIDATE}.wav; do
        cp "$PACKAGE/Sounds/$cue" "$kit/Sounds/"
    done
    chmod 755 "$res/rewrite/hsa-rewrite.sh" "$res/rewrite/hsa-patcher" "$res/rewrite/hsa-patcher-x64"
    {
        echo "# Written when the app was built"
        printf 'TITLE=%q\n' "$name"
        printf 'VERSION=%q\n' "$VERSION"
        printf 'UPDATE_REPO=%q\n' "$UPDATE_REPO"
        printf 'HELPER_BUNDLE_ID=%q\n' "$HELPER_ID"
        # Two builds of one version differ in this (launch.sh, copy_app)
        printf 'MOD_SUM=%q\n' "$(md5 -q "$PACKAGE/HearthstoneAccess.dll")"
    } > "$res/app-info.sh"
    finish_bundle "$folder" "$name" "$id" "$name for Mac" "$res/README.txt" "$res/changelog.txt" \
        "$OUT/docs/Quick-Install.txt" "$OUT/docs/installation.html" "$OUT/docs/key-bindings.html" "$OUT/docs/features.html"
}

# Old ZIPs can have the current version but a different mod or incomplete speech support.
copy_windows_release() {
    local rel="$1" dir="$REWRITE/dist/windows" name="Hearthstone Maccess for Windows"
    local current="$dir/$name.zip" legacy="$dir/Hearthstone Access for Windows.zip"
    local archive version pair_version="" dll size
    if [ ! -e "$current" ] && [ ! -e "$legacy" ]; then
        echo "No Windows build. The release is Mac only."
        return 0
    fi
    for archive in "$current" "$legacy"; do
        if ! version="$(unzip -p "$archive" "$name/files/VERSION" | tr -d '\r\n')" ||
           [ -z "$version" ] || [ "${pair_version:-$version}" != "$version" ]; then
            echo "Missing or inconsistent Windows packages. Run ./build-windows.sh again." >&2
            return 1
        fi
        pair_version="$version"
        [ "$version" = "$VERSION" ] || continue
        if ! unzip -tq "$archive" >/dev/null ||
           ! unzip -p "$archive" "$name/files/HearthstoneAccess.dll" | cmp -s - "$PACKAGE/HearthstoneAccess.dll"; then
            echo "$archive is damaged or contains a different mod build. Run ./build-windows.sh again." >&2
            return 1
        fi
        for dll in Tolk.dll SAAPI64.dll nvdaControllerClient64.dll; do
            if ! size="$(unzip -p "$archive" "$name/files/$dll" | wc -c)" || [ "$size" -eq 0 ]; then
                echo "Missing or empty $dll in $archive. Run ./build-windows.sh again." >&2
                return 1
            fi
        done
    done
    if [ "$pair_version" != "$VERSION" ]; then
        echo "No Windows build for $VERSION. The release is Mac only."
        return 0
    fi
    cp "$current" "$rel/Hearthstone-Maccess-for-Windows.zip"
    cp "$legacy" "$rel/Hearthstone-Access-for-Windows.zip"
}

# The files for a GitHub release, in rewrite/dist/release: the zips under the names the updater looks for,
# SHA256SUMS.txt, the release notes (the release's description) and the repository's front page (README.md)
build_release() {
    [ -n "$UPDATE_REPO" ] || { echo "Put the GitHub repository (owner/name) in $HERE/update-repo.txt first."; exit 1; }
    local rel="$REWRITE/dist/release"
    rm -rf "$rel" && mkdir -p "$rel"
    # Use the same signed app and instructions for manual installs and the ZIP updater.
    local dmg="$rel/Hearthstone-Maccess-for-Mac.dmg"
    hdiutil create -fs HFS+ -format UDZO -volname "Hearthstone Maccess" -nospotlight \
        -srcfolder "$OUT/main/zip/Hearthstone Maccess for Mac" "$dmg"
    hdiutil verify "$dmg"
    cp "$OUT/docs/Quick-Install.txt" "$rel/"
    cp "$OUT/Hearthstone Maccess for Mac.zip" "$rel/Hearthstone-Maccess-for-Mac.zip"
    # Versions up to Rewrite 0.4.1 update from the same files under the mod's old name: keep them in every release until
    # nobody has those versions any more
    cp "$OUT/Hearthstone Maccess for Mac.zip" "$rel/Hearthstone-Access-for-Mac.zip"
    # Windows (public since 30 November 2026): the zips from build-windows.sh, when they're this version. The one under the
    # old name is for updates from versions up to Rewrite 0.4.1 (build-windows.sh says how it differs).
    copy_windows_release "$rel"
    (cd "$rel" && shasum -a 256 *.zip *.dmg Quick-Install.txt > SHA256SUMS.txt)
    # The release templates supply the title. Keep the guide's lists and download links.
    sed -e '1,2d' -e 's/^## /### /' "$ROOT/docs/installation.md" > "$OUT/quick-install.md"
    local page
    for page in release-notes.md README.md; do
        sed -e "s|@VERSION@|$VERSION|g; s|@REPO@|$UPDATE_REPO|g" \
            -e "/^@QUICK_INSTALL@$/r $OUT/quick-install.md" -e '/^@QUICK_INSTALL@$/d' "$HERE/release/$page.in" > "$rel/$page"
    done
    if grep -rlaiF -e "$HOME" -e "$(id -un)" "$rel" >/dev/null; then echo "A local path or account name is in $rel!"; exit 1; fi
    echo "release files in $rel (tag: v$VERSION)"
}

# Every script the apps run goes through macOS's own bash (3.2), which reads some things differently from a newer
# bash: check them all with it before building
for script in "$HERE"/src/*.sh "$HERE"/src/*/*.sh "$REWRITE/install/hsa-rewrite.sh"; do
    /bin/bash -n "$script" || { echo "$script doesn't load in macOS's own bash"; exit 1; }
done

case "${1:-}" in
    main) build_main ;;
    all) build_main ;;
    release) build_main; build_release ;;
    *) echo "usage: make-app.sh main | all | release"; exit 2 ;;
esac
