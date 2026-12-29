#!/usr/bin/env bash
# Tests the Android app on a running emulator. Arguments: test build (-p:UiTest=true), release build, output folder, ARM release build, and optionally the parts of test.js to run.
set -uo pipefail
cd "$(dirname "$0")"; app=io.github.shafiur2000.grammarmaster; out=$3; mkdir -p "$out"; bad=0
dump() { for _ in 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15; do sleep 4; adb shell uiautomator dump /sdcard/ui.xml > /dev/null 2>&1 && adb shell cat /sdcard/ui.xml > "$out/$1.xml" && grep -q "$2" "$out/$1.xml" && return 0; done; return 1; }
check() { if "${@:2}"; then echo "ok: $1"; else echo "FAIL: $1"; bad=1; fi; }
start() { adb shell monkey -p $app -c android.intent.category.LAUNCHER 1 > /dev/null 2>&1; }
adb shell getprop ro.build.version.release; adb shell dumpsys webviewupdate | grep -i 'current webview' ; adb shell settings put global window_animation_scale 0; adb shell settings put global transition_animation_scale 0

# The test build, operated like a learner would.
adb install "$1" || { echo "FAIL: the test build does not install"; exit 1; }; adb logcat -c; (adb logcat -v time > "$out/live.log" &) ; (while sleep 2; do timeout 5 adb shell "date +%T; top -b -n 1 -m 5 -o %CPU,RES,ARGS | tail -6; dumpsys input_method | grep -m1 mInputShown"; done > "$out/top.log" 2>&1 &)
timeout 300 node test.js emulator "$out" "${@:5}" || bad=1
echo "=== TOP"; tail -60 "$out/top.log"; echo "=== LOG"; grep -v "chatty\|EGL_emul" "$out/live.log" | tail -120 | cut -c1-230; echo "=== DONE"; ps aux | grep qemu | head -2 | cut -c1-120; timeout 20 adb logcat -d > "$out/test.log"; grep -E "FATAL EXCEPTION|Fatal signal|Unhandled error" "$out/test.log" | head; exit $bad
