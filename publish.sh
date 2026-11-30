#!/bin/bash

# Wrapper script for the F# publish script. Each package is released independently.
#
# Usage:
#   ./publish.sh flap [--dry-run]       # release Flap       (tag flap-vX.Y.Z)
#   ./publish.sh console [--dry-run]    # release Flap.Console (tag flap-console-vX.Y.Z)
#
# --dry-run simulates the process without making any changes to disk or git.
# Release Flap.Console first when Flap needs a newer Flap.Console than the one on NuGet.

set -euo pipefail

package="${1:-}"
case "$package" in
  flap)    name="Flap";         tag="flap-v" ;;
  console) name="Flap.Console"; tag="flap-console-v" ;;
  *) echo "Usage: $0 <flap|console> [--dry-run]" >&2; exit 1 ;;
esac
shift

dotnet fsi scripts/publish.fsx \
  --allow-dirty \
  --fsproj "src/$name/$name.fsproj" \
  --changelog "src/$name/CHANGELOG.md" \
  --tag-prefix "$tag" \
  --solution "flap.slnx" \
  "$@"
