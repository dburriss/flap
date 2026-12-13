#!/usr/bin/env bash
# Publishes every sample that sets <PublishAot> as a Native AOT binary and runs it with --help.
# The samples treat warnings as errors, so an IL2xxx/IL3xxx trim or AOT warning fails the publish.
#
#   scripts/check-aot-samples.sh                 all samples, for this machine's runtime id
#   scripts/check-aot-samples.sh Flap.Handlers   only the samples whose path contains the argument
#   RID=linux-x64 scripts/check-aot-samples.sh   choose the runtime id (default: osx-arm64 on Apple silicon, else linux-x64)
#
# A successful publish is not proof the binary works (printf-style formatting publishes and then
# crashes at run time), so each binary is run too. Exercise real commands in a sample's own tests.
set -euo pipefail

cd "$(dirname "$0")/.."

if [[ -z "${RID:-}" ]]; then
  case "$(uname -s)-$(uname -m)" in
    Darwin-arm64) RID=osx-arm64 ;;
    Darwin-x86_64) RID=osx-x64 ;;
    Linux-aarch64) RID=linux-arm64 ;;
    *) RID=linux-x64 ;;
  esac
fi

# Samples that need a real terminal to start: published, but not run.
PUBLISH_ONLY=" Flap.TuiSpike "

filter="${1:-}"
out="$(mktemp -d)"
trap 'rm -rf "$out"' EXIT

failed=()
count=0
while IFS= read -r proj; do
  [[ -n "$filter" && "$proj" != *"$filter"* ]] && continue
  name="$(basename "$proj" .fsproj)"
  dest="$out/${proj//\//_}"  # by path: two samples can share a project name (Ops.Cli)
  count=$((count + 1))
  echo "== $name ($RID)"
  if ! dotnet publish "$proj" -c Release -r "$RID" -o "$dest" --nologo -v q; then
    failed+=("$name (publish)")
    continue
  fi
  if [[ "$PUBLISH_ONLY" == *" $name "* ]]; then
    echo "   published (not run: needs a terminal)"
    continue
  fi
  asm="$(sed -n 's|.*<AssemblyName>\(.*\)</AssemblyName>.*|\1|p' "$proj" | head -n1)"
  exe="$dest/${asm:-$name}"
  if ! "$exe" --help > /dev/null; then
    failed+=("$name (--help)")
    continue
  fi
  echo "   ok"
done < <(grep -rl --include='*.fsproj' '<PublishAot>true</PublishAot>' samples | sort)

if [[ $count -eq 0 ]]; then
  echo "no AOT sample matched" >&2
  exit 1
fi
if [[ ${#failed[@]} -gt 0 ]]; then
  printf 'FAILED: %s\n' "${failed[@]}" >&2
  exit 1
fi
echo "all $count AOT sample(s) published and ran"
