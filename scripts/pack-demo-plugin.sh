#!/usr/bin/env bash
# Publishes a demo plugin as a Native AOT binary and packs ONLY the executable into a release asset:
#
#   scripts/pack-demo-plugin.sh <prompts|ops> <osx-arm64|linux-x64|win-x64> [out-dir]
#
# The asset is <out-dir>/flap-demo-<plugin>-<os>-<arch>.tar.gz (osx, linux) or .zip (win), holding one file named
# flap-demo-<plugin> (flap-demo-<plugin>.exe on Windows): no .pdb, no .xml. The names are what the host's gh: and
# ghcli: installers look for (Flap.Plugins.Dotnet picks the asset by os word, arch word and the plugin's file name).
# Native AOT cannot cross-compile: run it on the OS of the runtime id. out-dir defaults to ./artifacts.
set -euo pipefail

plugin="${1:?usage: $0 <prompts|ops> <rid> [out-dir]}"
rid="${2:?usage: $0 <prompts|ops> <rid> [out-dir]}"
out="${3:-artifacts}"

cd "$(dirname "$0")/.."

case "$plugin" in
  prompts) proj="samples/Flap.Demo.Plugins/prompts/Prompts.Cli/Prompts.Cli.fsproj" ;;
  ops)     proj="samples/Flap.Demo.Plugins/ops/Ops.Cli/Ops.Cli.fsproj" ;;
  *) echo "unknown plugin '$plugin' (prompts or ops)" >&2; exit 1 ;;
esac

case "$rid" in
  osx-arm64|linux-x64|win-x64) ;;
  *) echo "unsupported runtime id '$rid' (osx-arm64, linux-x64 or win-x64)" >&2; exit 1 ;;
esac

os="${rid%%-*}"
arch="${rid#*-}"
exe="flap-demo-$plugin"
file="$exe"
[[ "$os" == "win" ]] && file="$exe.exe"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
mkdir -p "$out"
out="$(cd "$out" && pwd)"

dotnet publish "$proj" -c Release -r "$rid" -o "$work/publish" --nologo -v q

[[ -f "$work/publish/$file" ]] || { echo "publish produced no $file" >&2; ls "$work/publish" >&2; exit 1; }
mkdir "$work/pack"
cp "$work/publish/$file" "$work/pack/$file"

if [[ "$os" == "win" ]]; then
  asset="$out/flap-demo-$plugin-$os-$arch.zip"
  rm -f "$asset"
  if command -v zip > /dev/null; then
    (cd "$work/pack" && zip -q -j "$asset" "$file")
  else
    (cd "$work/pack" && 7z a -tzip "$(cygpath -w "$asset" 2> /dev/null || echo "$asset")" "$file" > /dev/null)
  fi
else
  asset="$out/flap-demo-$plugin-$os-$arch.tar.gz"
  chmod +x "$work/pack/$file"
  tar -czf "$asset" -C "$work/pack" "$file"
fi

echo "$asset"
