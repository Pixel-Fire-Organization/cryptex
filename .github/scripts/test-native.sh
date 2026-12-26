#!/usr/bin/env bash
# Builds a C program with the header and the library from pack-native.sh, and runs it.
# test-native.sh <folder with cryptex.h and the library> <the program cryptex, which compiles the scripts>
set -euo pipefail
repository="$(cd "$(dirname "$0")/../.." && pwd)"
library="$(cd "$1" && pwd)"
cryptex="$(cd "$(dirname "$2")" && pwd)/$(basename "$2")"

folder="$(mktemp -d)"
trap 'rm -rf "$folder"' EXIT
cd "$folder"

scripts=()
for source in "$repository"/Tests/Cryptex.PackageTest/Scripts/*; do
  script="${source##*.}.crx"
  "$cryptex" compile "$source" -o "$script"
  scripts+=("$script")
done
openssl ecparam -name prime256v1 -genkey -noout -out private.pem
openssl ec -in private.pem -pubout -outform DER -out public.der
"$cryptex" compile "$repository/Tests/Cryptex.PackageTest/Scripts/test.js" -o signed.crx --release --key private.pem

cp "$repository/Tests/IntegrationTests/Native/test.c" .
warnings=(-std=c99 -Wall -Wextra -Wpedantic -Werror)
if [ -f "$library/cryptex_native.lib" ]; then
  cp "$library"/cryptex_native.* .
  clang "${warnings[@]}" -D_CRT_SECURE_NO_WARNINGS -I "$library" test.c cryptex_native.lib -o test.exe
else
  clang "${warnings[@]}" -I "$library" test.c -L "$library" -lcryptex_native -Wl,-rpath,"$library" -o test.exe
fi

# C++ programs can use the header too.
echo '#include "cryptex.h"' > header.cpp
clang++ -Wall -Wextra -Wpedantic -Werror -I "$library" -fsyntax-only header.cpp

./test.exe signed.crx public.der "${scripts[@]}"
