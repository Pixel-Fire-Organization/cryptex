#!/usr/bin/env bash
# Makes the two packages.
# pack.sh <output folder> <with debug symbols: true or false> [version] [folder with the Python parsers of other platforms]
set -euo pipefail
cd "$(dirname "$0")/../.."

options=(-c Release -o "$1" "-p:IncludeDebugSymbols=$2")
if [ -n "${3:-}" ]; then options+=("-p:Version=$3"); fi

dotnet pack Cryptex/Cryptex "${options[@]}"
# The tool runs on the installed .NET, so that one package fits every platform.
dotnet pack CLI/Cryptex.Cli "${options[@]}" -p:PublishAot=false -p:UseAppHost=false "-p:OtherPythonParsers=${4:-}"
