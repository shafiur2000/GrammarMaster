#!/usr/bin/env bash
# Builds the content, runs the tests, publishes the win-x64 app, and packs the installer, portable zip, and source zip into releases/.
# Needs: .NET 10 SDK, NSIS 3 (makensis), zip. Runs on Linux, macOS, or Windows (Git Bash).
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props); out="$PWD/releases"; work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir -p "$out"
dotnet run --project src/GrammarMaster.Content -c Release -- build .
[ "${SKIP_TESTS:-}" = 1 ] || dotnet test tests/GrammarMaster.Tests -c Release
dotnet publish src/GrammarMaster.App -c Release -r win-x64 --self-contained -p:DebugType=none -o "$work/app"
pk="$(dotnet nuget locals global-packages -l | sed 's/.*: //')"
for p in microsoft.netcore.app.runtime.win-x64 microsoft.windowsdesktop.app.runtime.win-x64; do
  d=$(ls -d "$pk/$p"/* | sort -V | tail -1); n=$([[ $p == *desktop* ]] && echo WPF || echo NET)
  for f in "$d"/LICENSE* "$d"/THIRD-PARTY-NOTICES*; do [ -f "$f" ] && cp "$f" "$work/app/$n-$(basename "$f" .TXT).txt"; done
done
for f in "$work"/app/*; do echo "Delete \"\$INSTDIR\\$(basename "$f")\""; done > "$work/files.nsh"
makensis -V2 -DVERSION="$version" -DSOURCE="$work/app" -DFILES="$work/files.nsh" -DOUTPUT="$out/GrammarMaster-$version-win-x64-setup.exe" installer/GrammarMaster.nsi & pack=$!
rm -f "$out/GrammarMaster-$version-win-x64-portable.zip" "$out/GrammarMaster-$version-source.zip"
mkdir "$work/zip"; cp -r "$work/app" "$work/zip/GrammarMaster"; (cd "$work/zip" && zip -qr9 "$out/GrammarMaster-$version-win-x64-portable.zip" GrammarMaster)
git archive --format=zip --prefix="GrammarMaster-$version/" -o "$out/GrammarMaster-$version-source.zip" HEAD
wait $pack
(cd "$out" && sha256sum GrammarMaster-"$version"-* > SHA256SUMS.txt)
ls -l "$out"
