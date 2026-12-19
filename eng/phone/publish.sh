#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
output=bin/android
source_dir=../../libs/bond
if [[ $# -gt 0 ]]; then
  revision=$(git -C "$source_dir" rev-parse --verify --end-of-options "$1^{commit}")
  snapshot=$(mktemp -d ../../libs/.bond-phone.XXXXXX)
  trap 'rm -r -- "$snapshot"' EXIT
  git -C "$source_dir" archive "$revision" src | tar -x -C "$snapshot"
  source_dir="$snapshot"
  output=bin/baseline
  echo "Comparing against Bond $revision"
fi
ndk=${ANDROID_NDK_HOME:-"${ANDROID_HOME:-$HOME/.android-sdk}/ndk/android-ndk-r27d"}
llvm="$ndk/toolchains/llvm/prebuilt/linux-x86_64"
export PATH="$llvm/bin:$PATH"
dotnet publish Studio.Phone.csproj -c Release -r linux-bionic-arm64 \
  -p:PublishAotUsingRuntimePack=true -p:DisableUnsupportedError=true \
  -p:CppCompilerAndLinker="$llvm/bin/aarch64-linux-android21-clang" \
  -p:SysRoot="$llvm/sysroot" -p:ObjCopyName="$llvm/bin/llvm-objcopy" \
  -p:IlcInstructionSet=base%2Caes%2Ccrc%2Csha1%2Csha2 \
  -p:BondSource="$source_dir" -o "$output"
