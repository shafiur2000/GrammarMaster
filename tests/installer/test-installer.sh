#!/usr/bin/env bash
# Tests install, start, upgrade, and uninstall under Wine. Usage: test-installer.sh <setup.exe> <empty Wine prefix with fonts> <work folder> [released earlier setup.exe]
# Needs makensis, python3, xdotool, imagemagick, and a running X display. An "old version" is built here from the same app plus an obsolete file.
set -u; setup=$(realpath "$1"); export WINEPREFIX=$2; work=$3; repo=$(cd "$(dirname "$0")/../.." && pwd); mkdir -p "$work"
export GRAMMARMASTER_SOFTWARE_RENDER=1 WINEDEBUG=-all; user=$(ls "$WINEPREFIX/drive_c/users" | grep -v Public | head -1)
L="$WINEPREFIX/drive_c/users/$user/AppData/Local"; app="$L/Programs/GrammarMaster"; data="$L/GrammarMaster"; sm="$WINEPREFIX/drive_c/users/$user/AppData/Roaming/Microsoft/Windows/Start Menu/Programs/GrammarMaster"; pass=0; fail=0
ok() { if eval "$2"; then echo "PASS  $1"; pass=$((pass+1)); else echo "FAIL  $1"; fail=$((fail+1)); fi; }
sql() { python3 - "$1" "$2" <<'P'
import sqlite3,sys
c=sqlite3.connect(sys.argv[1]); r=c.executescript(sys.argv[2]) if ';' in sys.argv[2] else c.execute(sys.argv[2]).fetchall(); c.commit(); print(r[0][0] if isinstance(r,list) and r else '')
P
}
start() { wine "$app/GrammarMaster.exe" >/dev/null 2>&1 & for i in $(seq 60); do id=$(xdotool search --name '^GrammarMaster$' 2>/dev/null | tail -1); [ -n "$id" ] && break; sleep .5; done; sleep 4; }
stop() { wine taskkill /IM GrammarMaster.exe >/dev/null 2>&1; for i in $(seq 20); do xdotool search --name '^GrammarMaster$' >/dev/null 2>&1 || break; sleep .5; done; wineserver -w; }

wine "$setup" /S; ok "Silent install succeeds" "[ $? = 0 ]"
ok "Program, uninstaller, and shortcuts are there" '[ -f "$app/GrammarMaster.exe" ] && [ -f "$app/Uninstall.exe" ] && [ -f "$sm/GrammarMaster.lnk" ]'
ok "Windows lists the app for removal" 'wine reg query "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\GrammarMaster" /v DisplayVersion | grep -q "[0-9]\.[0-9]"'
start; ok "Installed app opens a window" '[ -n "$id" ]'; import -window root "$work/installed.png"
ok "First start creates progress and lessons" '[ -f "$data/user.db" ] && [ "$(sql "$data/content.db" "SELECT count(*) FROM GrammarTopics")" -ge 214 ]'
ok "The log has no errors" '! grep -hE "\"level\":\"(Error|Critical)\"" "$data"/logs/* '
wine "$setup" /S; ok "Setup refuses to run while the app is open" "[ $? != 0 ]"; ok "The open app is still installed" '[ -f "$app/GrammarMaster.exe" ]'
stop; ok "App closes" '! xdotool search --name "^GrammarMaster$" >/dev/null 2>&1'
before=$(md5sum < "$data/user.db"); wine "$app/Uninstall.exe" /S _?="$(winepath -w "$app")"; ok "Uninstall succeeds" "[ $? = 0 ]"; rm -f "$app/Uninstall.exe"
ok "Program files are gone, progress stays" '[ -z "$(ls "$app")" ] && [ "$(md5sum < "$data/user.db")" = "$before" ]'

# An older version with an obsolete file, an older lesson build, and a progress file from before the last migration
old="$work/old"; rm -rf "$old"; mkdir -p "$old"; unzip -qj "${setup%setup.exe}portable.zip" -d "$old"; echo x > "$old/Obsolete.dll"
for f in "$old"/*; do echo "Delete \"\$INSTDIR\\$(basename "$f")\""; done > "$work/old.nsh"
sql "$old/content.db" "UPDATE ContentMeta SET Value='0.9.0-old' WHERE Key='BuildId'; UPDATE GrammarTopics SET Title='OLD TITLE' WHERE SortOrder=0;"
sed 's/SetCompressor.*/SetCompress off/' "$repo/installer/GrammarMaster.nsi" > "$repo/installer/.old.nsi"; makensis -V1 -DVERSION=0.9.0 -DSOURCE="$old" -DFILES="$work/old.nsh" -DOUTPUT="$work/old-setup.exe" "$repo/installer/.old.nsi"; rm "$repo/installer/.old.nsi"
rm -rf "$data"; mkdir -p "$data"; wine "$work/old-setup.exe" /S; cp "$old/content.db" "$data/content.db"
sql "$data/user.db" "$(cat "$repo/src/GrammarMaster.Data/Migrations/user/001_initial.sql") PRAGMA user_version=1; INSERT INTO UserNotes(Title,Body,UpdatedUtc) VALUES('Kept','note','2025-01-01T00:00:00Z'); INSERT INTO Bookmarks VALUES('np-structure','2025-01-01T00:00:00Z');"
echo mine > "$app/my-own-file.txt"
wine "$setup" /S; ok "Upgrade over an older version succeeds" "[ $? = 0 ]"
ok "Obsolete program file is removed; a file the user added stays" '[ ! -f "$app/Obsolete.dll" ] && [ -f "$app/my-own-file.txt" ]'
start; ok "Upgraded app opens a window" '[ -n "$id" ]'; stop
ok "Notes and bookmarks survive" '[ "$(sql "$data/user.db" "SELECT Title FROM UserNotes")" = Kept ] && [ "$(sql "$data/user.db" "SELECT count(*) FROM Bookmarks")" = 1 ]'
ok "Progress file was migrated after a backup" '[ "$(sql "$data/user.db" "PRAGMA user_version")" -ge 2 ] && ls "$data"/backups/*before-upgrade* >/dev/null'
ok "Lessons were updated" '[ "$(sql "$data/content.db" "SELECT count(*) FROM GrammarTopics WHERE Title='"'OLD TITLE'"'")" = 0 ]'
ok "The log has no errors after the upgrade" '! grep -hE "\"level\":\"(Error|Critical)\"" "$data"/logs/* '
wine "$app/Uninstall.exe" /S _?="$(winepath -w "$app")"; ok "Final uninstall removes the registration and shortcuts, keeps progress and the user's file" '! wine reg query "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\GrammarMaster" >/dev/null 2>&1 && [ ! -d "$sm" ] && [ -f "$data/user.db" ] && [ -f "$app/my-own-file.txt" ]'
if [ -n "${4:-}" ]; then # a real upgrade from a released version, with the progress that the older app made
  rm -rf "$data" "$app"; wine "$(realpath "$4")" /S; start; stop; ver() { wine reg query "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\GrammarMaster" /v DisplayVersion | grep -o "[0-9.]*[0-9]" | tail -1; }; v1=$(ver)
  sql "$data/user.db" "INSERT INTO UserNotes(Title,Body,UpdatedUtc) VALUES('Kept','note','2025-01-01T00:00:00Z'); INSERT INTO Bookmarks VALUES('np-structure','2025-01-01T00:00:00Z');"
  wine "$setup" /S; ok "Upgrade from the released $v1 succeeds" '[ $? = 0 ] && [ "$(ver)" != "$v1" ]'; start; ok "Upgraded release opens a window" '[ -n "$id" ]'; import -window root "$work/upgraded.png"; stop
  ok "Upgraded release has the new lessons, and keeps notes and bookmarks" '[ "$(sql "$data/content.db" "SELECT count(*) FROM GrammarTopics")" -ge 226 ] && [ "$(sql "$data/user.db" "SELECT Title FROM UserNotes")" = Kept ] && [ "$(sql "$data/user.db" "SELECT count(*) FROM Bookmarks")" = 1 ]'
  ok "The log has no errors after the release upgrade" '! grep -hE "\"level\":\"(Error|Critical)\"" "$data"/logs/* '; wine "$app/Uninstall.exe" /S _?="$(winepath -w "$app")"
fi
echo; echo "$pass passed, $fail failed"; [ $fail = 0 ]
