#!/usr/bin/env bash
# Tests the Android app on a running emulator. Arguments: test build (-p:UiTest=true), release build, output folder, ARM release build, and optionally the parts of test.js to run.
set -uo pipefail
cd "$(dirname "$0")"; app=io.github.shafiur2000.grammarmaster; out=$3; mkdir -p "$out"; bad=0
dump() { for _ in 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15; do sleep 4; adb shell uiautomator dump /sdcard/ui.xml > /dev/null 2>&1 && adb shell cat /sdcard/ui.xml > "$out/$1.xml" && grep -q "$2" "$out/$1.xml" && return 0; done; return 1; }
check() { if "${@:2}"; then echo "ok: $1"; else echo "FAIL: $1"; bad=1; fi; }
start() { adb shell monkey -p $app -c android.intent.category.LAUNCHER 1 > /dev/null 2>&1; }
adb shell getprop ro.build.version.release; adb shell dumpsys webviewupdate | grep -i 'current webview' ; adb shell settings put global window_animation_scale 0; adb shell settings put global transition_animation_scale 0

MEM='date +%T; cut -d" " -f1 /proc/uptime /proc/loadavg; grep -E "MemTotal|MemAvail|SwapFree" /proc/meminfo | tr "\n" " "; ps -A -o RSS,NAME --sort=-rss | head -7'
if [ "${5:-}" = idle ]; then for n in $(seq 60); do timeout 10 adb shell "$MEM" || { echo "OFFLINE at $n"; break; }; sleep 5; done; adb devices; exit 0; fi
# The test build, operated like a learner would.
adb install "$1" || { echo "FAIL: the test build does not install"; exit 1; }; adb logcat -c; (adb logcat -v time > "$out/live.log" &) ; (while sleep 4; do timeout 5 adb shell "$MEM" || echo OFFLINE; done > "$out/top.log" 2>&1 &)
timeout 420 node test.js emulator "$out" "${@:5}" || bad=1
echo "=== TOP"; tail -150 "$out/top.log"; echo "=== LOG"; grep -v "chatty\|EGL_emul" "$out/live.log" | tail -40 | cut -c1-230; echo "=== DONE"; ps aux | grep qemu | head -2 | cut -c1-120; timeout 20 adb logcat -d > "$out/test.log"; grep -E "FATAL EXCEPTION|Fatal signal|Unhandled error" "$out/test.log" | head; exit $bad
