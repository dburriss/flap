#!/usr/bin/env bash
# Compiles the Fable sample to TypeScript and type-checks it with `tsc --strict`, failing on any
# error in src/Flap.Console/. Errors elsewhere (fable_modules/, src/Flap/) are known and ignored for now.
#
#   scripts/check-fable-ts.sh
#   TSC_VERSION=7.0.2 scripts/check-fable-ts.sh   choose the TypeScript version (needs bun on PATH)
set -euo pipefail

cd "$(dirname "$0")/.."
root=$(pwd)
TSC_VERSION="${TSC_VERSION:-7.0.2}"
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT

command -v bun >/dev/null || { echo "bun is required" >&2; exit 2; }

dotnet tool restore >/dev/null
(cd samples/Flap.Fable && dotnet fable --lang ts -o "$out")

cd "$out"
# Fable puts the F# sources' output under src/<Project>/ (or nested paths); find the Flap.Console files.
files=$(find src Program.ts -name '*.ts' | sort)
console_count=$(echo "$files" | grep -c '^src/Flap.Console/' || true)
if [[ "$console_count" -eq 0 ]]; then
  echo "::error::no generated TypeScript found under src/Flap.Console/ (output layout changed?)" >&2
  find . -path ./fable_modules -prune -o -type d -print | head -20 >&2
  exit 2
fi
echo "Type-checking $(echo "$files" | wc -l | tr -d ' ') files ($console_count from Flap.Console)"

set +e
# shellcheck disable=SC2086
bunx --bun --package "typescript@$TSC_VERSION" tsc --noEmit --allowImportingTsExtensions \
  --target es2022 --module esnext --moduleResolution bundler --skipLibCheck --strict $files \
  >"$out/tsc.log" 2>&1
status=$?
set -e

total=$(grep -c 'error TS' "$out/tsc.log" || true)
mine=$(grep '^src/Flap.Console/' "$out/tsc.log" || true)

# tsc exits 0 (clean) or 2 (type errors). Anything else, or errors but no 'error TS' lines, is a crash.
if [[ "$status" -ne 0 && "$total" -eq 0 ]]; then
  echo "::error::tsc failed without reporting type errors (exit $status)" >&2
  cat "$out/tsc.log" >&2
  exit 2
fi

echo "tsc reported $total error(s) in total; ignoring those outside src/Flap.Console/"
if [[ -n "$mine" ]]; then
  echo "::error::TypeScript errors in src/Flap.Console/:" >&2
  echo "$mine" >&2
  exit 1
fi
echo "src/Flap.Console/ is tsc --strict clean"
