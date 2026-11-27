#!/usr/bin/env bash
# Installs and starts the app on the booted emulator, then collects the C22 lines from logcat. Exits non-zero when the app never reports DONE.
set -u -o pipefail

package="com.example.navigationorderrepro"
out="results/android"
mkdir -p "$out"

apk=$(find bin/Release -name "*-Signed.apk" | head -1)
[ -n "$apk" ] || { echo "No signed APK found."; exit 1; }

adb logcat -G 16M
timeout 300 adb install -r "$apk" > "$out/install.txt" 2>&1 || { sleep 10; timeout 300 adb install -r "$apk" > "$out/install.txt" 2>&1; } || { cat "$out/install.txt"; exit 1; }

adb logcat -c
timeout 60 adb shell monkey -p "$package" -c android.intent.category.LAUNCHER 1 > "$out/am-start.txt" 2>&1

waited=0
while [ "$waited" -lt 180 ]; do
    if adb logcat -d -s DOTNET:I | grep -q 'C22 \(DONE\|TIMEOUT\|ERROR\)'; then break; fi
    sleep 3
    waited=$((waited + 3))
done

adb logcat -d > "$out/logcat.txt"
adb logcat -d -s DOTNET:I | grep 'C22 ' | sed -E 's/^.*(C22 )/\1/' > "$out/console.txt"
cat "$out/console.txt"
grep -q 'C22 DONE' "$out/console.txt"
