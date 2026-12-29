#!/bin/bash
# Builds everything and makes the package in rewrite/dist/HearthstoneAccessRewrite:
#   hsa-rewrite.sh, hsa-patcher and hsa-patcher-x64 (Apple silicon and Intel; self-contained, no .NET needed), HearthstoneAccess.dll, Strings/, VERSION
# Then runs the core tests. Usage: ./build.sh
set -euo pipefail
cd "$(dirname "$0")"
# The game's teammate viewers (TeammateViewer, a UnityEngine.Object made with "new") always look null to == and !=,
# which silently broke the Duos teammate's choices (30 November 2026). Test them with "is null" or ReferenceEquals.
if grep -rniE '[A-Za-z]*(discover|hand|minion|hero|secret|gamemodebutton|heroselect)viewer[A-Za-z]* *[!=]= *null' Mod --include='*.cs' | grep -v '^\S*: *//' | grep .; then
    echo "A teammate viewer is compared with == null or != null (always true for them): use 'is null' instead."; exit 1
fi
# The bug report (mod options, F3) opens a new issue on the project's GitHub page: the same repository as the releases
REPO="$(tr -d ' \n' < app/update-repo.txt)"
grep -q "internal const string Repository = \"$REPO\";" Mod/LogReport.cs || { echo "Mod/LogReport.cs: Repository isn't $REPO (app/update-repo.txt)"; exit 1; }
OUT=dist/HearthstoneAccessRewrite
VERSION="$(sed -n 's/.*public const string Version = "\(.*\)";.*/\1/p' Mod/Entry.cs)"
rm -rf "$OUT" && mkdir -p "$OUT/Strings"
dotnet build Mod -c Release -nologo -v q
dotnet build Patcher -c Release -nologo -v q
dotnet publish Patcher -c Release -r osx-arm64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=true -p:EnableCompressionInSingleFile=true -nologo -v q -o dist/patcher-arm64
# Intel Macs (and Apple silicon under Rosetta): hsa-rewrite.sh picks this one by uname -m
dotnet publish Patcher -c Release -r osx-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=true -p:EnableCompressionInSingleFile=true -nologo -v q -o dist/patcher-x64
cp Mod/bin/Release/net472/HearthstoneAccess.dll "$OUT/"
cp dist/patcher-arm64/hsa-patcher "$OUT/"
cp dist/patcher-x64/hsa-patcher "$OUT/hsa-patcher-x64"
cp Mod/hooks.txt "$OUT/"
# Which patcher this is, by its source code (the published program differs from build to build even with the same
# code): the installer reuses the game file it prepared before when the game, the hooks and this are unchanged
cat Patcher/*.cs Patcher/Patcher.csproj | md5 -q > "$OUT/patcher-id.txt"
cp install/hsa-rewrite.sh "$OUT/" && chmod +x "$OUT/hsa-rewrite.sh" "$OUT/hsa-patcher" "$OUT/hsa-patcher-x64"
echo "$VERSION" > "$OUT/VERSION"
# Hearthstone Access's sound cues (Battlegrounds pair and triple hovers, Duos pings), installed to Accessibility/Sounds
mkdir -p "$OUT/Sounds"
for cue in BATTLEGROUNDS_{DUOS_PING_{CHECK,CROSS,QUESTION,WARP},HOVER_{,TEAMMATES_}{PAIR,TRIPLE}_CANDIDATE}.wav; do
    cp "/Applications/Hearthstone/Accessibility/Sounds/$cue" "$OUT/Sounds/"
done
# The message catalog (Hearthstone Access's own text, not game code): what the mod says, in each language
for d in /Applications/Hearthstone/Strings/*/; do
    [ -f "$d/ACCESSIBILITY.txt" ] && mkdir -p "$OUT/Strings/$(basename "$d")" && cp "$d/ACCESSIBILITY.txt" "$OUT/Strings/$(basename "$d")/"
done
# (the copy the mod installed, when it isn't with the game's own)
if [ ! -f "$OUT/Strings/enUS/ACCESSIBILITY.txt" ]; then
    for d in /Applications/Hearthstone/Accessibility/HearthstoneAccess/Strings/*/; do
        [ -f "$d/ACCESSIBILITY.txt" ] && mkdir -p "$OUT/Strings/$(basename "$d")" && cp "$d/ACCESSIBILITY.txt" "$OUT/Strings/$(basename "$d")/"
    done
fi
[ -f "$OUT/Strings/enUS/ACCESSIBILITY.txt" ] || { echo "Hearthstone Access's message catalog wasn't found: install Hearthstone Maccess first."; exit 1; }
# Apply the mod name and remove retired messages from the package copies only.
python3 -I app/prepare-strings.py "$OUT"/Strings/*/ACCESSIBILITY.txt
for f in "$OUT"/Strings/*/ACCESSIBILITY.txt; do
    if grep -n "Hearthstone Access" "$f"; then echo "The mod's old name is still in $f"; exit 1; fi
done
if grep -rn --include='*.cs' '"[^"]*Hearthstone Access[^"]*"' Mod Core | grep -v '^[^:]*:[0-9]*: *//' | grep 'Text\.Get'; then echo "The mod still says its old name (above)"; exit 1; fi
# The rewrite's own messages (the ones that catalog doesn't have), for the apps' "Change what the mod says"; this also
# stops the build when a message can't work (two wordings, a {n} part the code doesn't fill in). Scan Mod and Core only.
python3 -I app/make-rewrite-messages.py "$OUT/Strings/enUS/ACCESSIBILITY.txt" "$OUT/rewrite-messages.txt" Mod Core
# Every API the mod uses must exist in the game's own (trimmed) libraries
REFS="$(mktemp -d)"; cp "/Applications/Hearthstone/Accessibility/backup/Assembly-CSharp.original.dll" "$REFS/Assembly-CSharp.dll"
dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll refcheck "$OUT/HearthstoneAccess.dll" "$REFS" /Applications/Hearthstone/Hearthstone.app/Contents/Resources/Data/Managed
# The hooks must apply to this game build and produce verifiable code with nothing missing
HSA_MANAGED=/Applications/Hearthstone/Hearthstone.app/Contents/Resources/Data/Managed dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll patch "$REFS/Assembly-CSharp.dll" "$REFS/patched.dll" Mod/hooks.txt
dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll ilcheck "$REFS/patched.dll" "$REFS/Assembly-CSharp.dll" /Applications/Hearthstone/Hearthstone.app/Contents/Resources/Data/Managed
mkdir "$REFS/p" && cp "$REFS/patched.dll" "$REFS/p/Assembly-CSharp.dll"
dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll refcheck "$REFS/p/Assembly-CSharp.dll" /Applications/Hearthstone/Hearthstone.app/Contents/Resources/Data/Managed
# Every game name the mod looks up by reflection must be on the list, and everything on the list must exist
python3 tools/check-names.py
HSA_MANAGED=/Applications/Hearthstone/Hearthstone.app/Contents/Resources/Data/Managed dotnet Patcher/bin/Release/net8.0/hsa-patcher.dll has "$REFS/Assembly-CSharp.dll" $(grep -v '^#' Mod/game-names.txt)
rm -rf "$REFS"
dotnet build Tests -nologo -v q
dotnet Tests/bin/Debug/net8.0/Tests.dll
# Public-build rules: nothing from this Mac's home folder (the user's name) in any file
if grep -rqa -- "$HOME" "$OUT"; then echo "The home folder path is in the package:"; grep -rl -a "$HOME" "$OUT"; exit 1; fi
# Everything speaks from the game's data: only the general popup reader may read the screen
python3 -I tools/measure.py .
echo "Package: $OUT ($VERSION)"
