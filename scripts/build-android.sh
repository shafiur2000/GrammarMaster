#!/usr/bin/env bash
# Builds the Android app into releases/. Needs: .NET 10 SDK with "dotnet workload install maui-android", a JDK (17 or 21), and the Android SDK (ANDROID_HOME).
# Without a key, the app is signed with a test key. Such an app cannot update one that was signed with the real key.
# For the real key, set ANDROID_KEYSTORE (file) and ANDROID_KEY_PASSWORD. Keep the key: Android accepts updates only with the same one.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props); mkdir -p releases; key=()
if [ -n "${ANDROID_KEYSTORE:-}" ]; then export ANDROID_KEY_PASSWORD; key=(-p:AndroidKeyStore=true "-p:AndroidSigningKeyStore=$ANDROID_KEYSTORE" -p:AndroidSigningKeyAlias=grammarmaster -p:AndroidSigningKeyPass=env:ANDROID_KEY_PASSWORD -p:AndroidSigningStorePass=env:ANDROID_KEY_PASSWORD); fi
dotnet publish src/GrammarMaster.Android -c Release -p:AndroidSdkDirectory="${ANDROID_HOME:?Set ANDROID_HOME to the Android SDK folder}" "${key[@]}" "$@"
cp src/GrammarMaster.Android/bin/Release/net10.0-android/publish/*-Signed.apk "releases/GrammarMaster-$version-android.apk"
(cd releases && sha256sum "GrammarMaster-$version-android.apk" | tee "GrammarMaster-$version-android.apk.sha256")
