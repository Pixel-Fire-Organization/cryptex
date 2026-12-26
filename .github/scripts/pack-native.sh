#!/usr/bin/env bash
# Publishes the native library and makes the archive for a release.
# pack-native.sh <win-x64 or linux-x64> <output folder>
set -euo pipefail
cd "$(dirname "$0")/../.."

platform="$1"
folder="$2/cryptex-$platform"
mkdir -p "$folder"

published="$(mktemp -d)"
trap 'rm -rf "$published"' EXIT
dotnet publish Cryptex/Cryptex.Native -c Release -r "$platform" -o "$published"

# The DLL keeps its name, because the import library contains it.
case "$platform" in
  win-*)
    cp "$published/cryptex_native.dll" "$folder"
    cp "Cryptex/Cryptex.Native/bin/Release/net10.0/$platform/native/cryptex_native.lib" "$folder"
    ;;
  *)
    cp "$published/cryptex_native.so" "$folder/libcryptex_native.so"
    # Docs/Specs/NativeLibrary.md names the oldest glibc that works. A newer build computer could raise it unnoticed.
    needed="$(objdump -T "$folder/libcryptex_native.so" | grep -oE 'GLIBC_[0-9.]+' | sort -uV | tail -1)"
    echo "The library needs $needed."
    if [ "$(printf '%s\n' "$needed" GLIBC_2.35 | sort -V | tail -1)" != GLIBC_2.35 ]; then
      echo "This is newer than GLIBC_2.35." >&2
      exit 1
    fi
    ;;
esac
cp Cryptex/Cryptex.Native/cryptex.h Cryptex/Cryptex.Native/THIRD-PARTY-NOTICES.txt LICENSE "$folder"

# The library contains parts of .NET, which has notices of its own.
packages="${NUGET_PACKAGES:-$HOME/.nuget/packages}"
version="$(grep -oE 'ILCompiler/[0-9][^"]*' -i -m 1 Cryptex/Cryptex.Native/obj/project.assets.json | cut -d / -f 2)"
cp "$packages/microsoft.dotnet.ilcompiler/$version/THIRD-PARTY-NOTICES.TXT" "$folder/DOTNET-NOTICES.txt"

tar -czf "$folder.tar.gz" -C "$2" "cryptex-$platform"
