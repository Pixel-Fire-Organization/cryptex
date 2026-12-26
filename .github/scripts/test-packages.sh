#!/usr/bin/env bash
# Uses the packages as an application does: installs the tool, compiles scripts, and runs them in a program with Native AOT.
# test-packages.sh <folder with the packages> <with debug symbols: true or false>
set -euo pipefail
repository="$(cd "$(dirname "$0")/../.." && pwd)"
packages="$(cd "$1" && pwd)"
if command -v cygpath > /dev/null; then packages="$(cygpath -m "$packages")"; fi

package="$(ls "$packages" | grep -E '^Cryptex\.[0-9].*\.nupkg$')"
version="${package#Cryptex.}"
version="${version%.nupkg}"

for file in "$packages"/*.nupkg; do
  # The names in a zip file are not compressed.
  symbols=false
  if grep -qaE '[A-Za-z]\.pdb' "$file"; then symbols=true; fi
  if [ "$symbols" != "$2" ]; then echo "$file: Debug symbols: $symbols, expected: $2" >&2; exit 1; fi
done

folder="$(mktemp -d)"
trap 'rm -rf "$folder"' EXIT
# An empty cache, because it could have other packages with this version.
export NUGET_PACKAGES="$folder/cache"
if command -v cygpath > /dev/null; then NUGET_PACKAGES="$(cygpath -m "$NUGET_PACKAGES")"; fi
cp -r "$repository/Tests/Cryptex.PackageTest" "$folder/app"
rm -rf "$folder/app/bin" "$folder/app/obj"
cat > "$folder/nuget.config" << EOF
<configuration>
  <packageSources>
    <clear />
    <add key="built" value="$packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="built"><package pattern="Cryptex" /><package pattern="Cryptex.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
EOF

cd "$folder"
dotnet tool install Cryptex.Cli --version "$version" --tool-path tool
./tool/cryptex --version
for source in app/Scripts/*; do
  ./tool/cryptex compile "$source" -o "app/${source##*.}.crx"
done

dotnet publish app -c Release -o out "-p:CryptexPackageVersion=$version"
./out/Cryptex.PackageTest app/*.crx
