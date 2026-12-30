#!/usr/bin/env bash
# Tests the Android app on a running emulator. Arguments: test build (-p:UiTest=true), release build, output folder, ARM release build.
set -uo pipefail
cd "$(dirname "$0")"; app=io.github.shafiur2000.grammarmaster; out=$3; mkdir -p "$out"; bad=0
# The home screen of a new emulator often stops responding, and Android's message about it covers the app. A message about GrammarMaster itself stays.
calm() {
  adb shell uiautomator dump /sdcard/ui.xml > /dev/null 2>&1; local ui at; ui=$(adb shell cat /sdcard/ui.xml 2> /dev/null); case "$ui" in *GrammarMaster\ isn*responding*) return;; *isn*responding*) ;; *) return;; esac
  at=$(echo "$ui" | grep -oE 'text="Close app"[^>]*bounds="\[[0-9]+,[0-9]+\]\[[0-9]+,[0-9]+\]"' | grep -oE '[0-9]+,[0-9]+' | tr ',\n' '  '); set -- $at; [ $# = 4 ] && echo "closed a message of the emulator" && adb shell input tap $((($1+$3)/2)) $((($2+$4)/2)); sleep 1
}
dump() { for _ in 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15; do sleep 4; calm; adb shell uiautomator dump /sdcard/ui.xml > /dev/null 2>&1 && adb shell cat /sdcard/ui.xml > "$out/$1.xml" && grep -q "$2" "$out/$1.xml" && return 0; done; return 1; }
check() { if "${@:2}"; then echo "ok: $1"; else echo "FAIL: $1"; bad=1; fi; }
# Android's own tools can crash too, such as the one that reads the screen. The lines after a crash name the process.
crashes() { adb logcat -d | grep -E -A2 "FATAL EXCEPTION|Fatal signal"; }
start() { adb shell monkey -p $app -c android.intent.category.LAUNCHER 1 > /dev/null 2>&1; }
adb shell getprop ro.build.version.release; adb shell dumpsys webviewupdate | grep -i 'current webview' ; adb shell settings put global hide_error_dialogs 1; adb shell settings put global window_animation_scale 0; adb shell settings put global transition_animation_scale 0

# A new emulator is overloaded for some minutes by Android's and Google's own startup work, and can freeze if tests are added to that.
for n in $(seq 60); do load=$(adb shell cut -d. -f1 /proc/loadavg | tr -d '\r'); [ "$n" -gt 9 ] && [ "${load:-99}" -lt 4 ] && break; sleep 5; done; echo "load $load after $n checks"

calm

# The release build, as people install it, with the network switched off.
adb shell cmd connectivity airplane-mode enable || true; adb install "$2" || { echo "FAIL: the release app does not install"; exit 1; }; adb logcat -c; start
if [ "$(adb shell dumpsys webviewupdate | sed -n 's/.*Current WebView package.*, \([0-9]*\)\..*/\1/p')" -lt 94 ]; then # the WebView that came with older emulators cannot show the app
  check "it explains that the WebView is too old" dump release 'needs a newer Android System WebView'; adb exec-out screencap -p > "$out/release.png"; exit $bad
fi
check "it starts and shows the first page" dump release 'Start learning'; adb exec-out screencap -p > "$out/release.png"
crashes > "$out/crashes.txt"; cat "$out/crashes.txt"; check "it does not crash" sh -c '! grep -q "$1" "$2"' - grammarmaster "$out/crashes.txt"; adb shell am start -W -n "$(adb shell cmd package resolve-activity --brief $app | tail -1 | tr -d '\r')" | grep -E 'TotalTime|Status'
adb shell am force-stop $app; adb shell am start -W -n "$(adb shell cmd package resolve-activity --brief $app | tail -1 | tr -d '\r')" | grep -E 'LaunchState|TotalTime'; check "it starts a second time" dump release2 'Start learning'; adb shell dumpsys meminfo $app | grep 'TOTAL PSS'; for n in 1 2 3 4 5; do adb shell pm clear $app > /dev/null; start; check "fresh start $n" dump "fresh$n" 'Start learning'; done
adb logcat -d > "$out/release.log"; adb uninstall $app > /dev/null

# The file that people install contains ARM code. Newer emulators can translate it, if slowly.
if adb shell getprop ro.product.cpu.abilist | grep -q arm64; then
  adb install --abi arm64-v8a "$4" && { adb logcat -c; start; check "the ARM app starts (translated)" dump arm 'Start learning'; adb exec-out screencap -p > "$out/arm.png"; adb logcat -d | grep -E "FATAL EXCEPTION|Fatal signal" | head -3; adb uninstall $app > /dev/null; }
fi

# The test build, operated like a learner would.
adb install "$1" || { echo "FAIL: the test build does not install"; exit 1; }; adb logcat -c; node test.js emulator "$out" || bad=1
adb logcat -d > "$out/test.log"; grep -E "FATAL EXCEPTION|Fatal signal|Unhandled error" "$out/test.log" | head; exit $bad
