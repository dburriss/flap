#!/usr/bin/env bash
# Publishes the `flap` command (src/Flap.Cli) as a Native AOT binary and packs ONLY the executable into a release asset:
#
#   scripts/pack-cli.sh <osx-arm64|osx-x64|linux-x64|linux-arm64|win-x64> [out-dir]
#
# The asset is <out-dir>/flap-<os>-<arch>.tar.gz (osx, linux) or .zip (win), holding one file named flap (flap.exe on
# Windows): no .pdb, no .xml. The project's AssemblyName is flap-cli (a `flap` assembly would clash with Flap.dll on
# case-insensitive file systems), so the published binary is renamed on the way into the archive.
# Native AOT cannot cross-compile: run it on the OS (and CPU) of the runtime id. out-dir defaults to ./artifacts.
set -euo pipefail

rid="${1:?usage: $0 <rid> [out-dir]}"
out="${2:-artifacts}"

cd "$(dirname "$0")/.."

case "$rid" in
  osx-arm64|osx-x64|linux-x64|linux-arm64|win-x64) ;;
  *) echo "unsupported runtime id '$rid' (osx-arm64, osx-x64, linux-x64, linux-arm64 or win-x64)" >&2; exit 1 ;;
esac

proj="src/Flap.Cli/Flap.Cli.fsproj"
os="${rid%%-*}"
arch="${rid#*-}"
built="flap-cli"
file="flap"
if [[ "$os" == "win" ]]; then built="flap-cli.exe"; file="flap.exe"; fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
mkdir -p "$out"
out="$(cd "$out" && pwd)"

dotnet publish "$proj" -c Release -r "$rid" -o "$work/publish" --nologo -v q

[[ -f "$work/publish/$built" ]] || { echo "publish produced no $built" >&2; ls "$work/publish" >&2; exit 1; }
mkdir "$work/pack"
cp "$work/publish/$built" "$work/pack/$file"

if [[ "$os" == "win" ]]; then
  asset="$out/flap-$os-$arch.zip"
  rm -f "$asset"
  if command -v zip > /dev/null; then
    (cd "$work/pack" && zip -q -j "$asset" "$file")
  else
    (cd "$work/pack" && 7z a -tzip "$(cygpath -w "$asset" 2> /dev/null || echo "$asset")" "$file" > /dev/null)
  fi
else
  asset="$out/flap-$os-$arch.tar.gz"
  chmod +x "$work/pack/$file"
  tar -czf "$asset" -C "$work/pack" "$file"
fi

echo "$asset"
