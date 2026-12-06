#!/bin/bash

# Wrapper script for the F# publish script. Each package is released independently.
#
# Usage:
#   ./publish.sh [--dry-run]            # no package given: pick one from a menu
#   ./publish.sh flap [--dry-run]       # release Flap       (tag flap-vX.Y.Z)
#   ./publish.sh console [--dry-run]    # release Flap.Console (tag flap-console-vX.Y.Z)
#   ./publish.sh testing [--dry-run]    # release Flap.Testing (tag flap-testing-vX.Y.Z)
#
# --dry-run simulates the process without making any changes to disk or git.
# Release Flap.Console first when Flap needs a newer Flap.Console than the one on NuGet, and Flap first when
# Flap.Testing needs a newer Flap than the one on NuGet.

set -euo pipefail

# No package (or only flags) given: choose from a menu.
package=""
if [ $# -gt 0 ] && [[ "$1" != -* ]]; then
  package="$1"
  shift
else
  PS3="Package to release: "
  select choice in flap console testing; do
    if [ -n "$choice" ]; then package="$choice"; break; fi
  done
  [ -n "$package" ] || { echo "No package selected." >&2; exit 1; }
fi

case "$package" in
  flap)    name="Flap";         tag="flap-v" ;;
  console) name="Flap.Console"; tag="flap-console-v" ;;
  testing) name="Flap.Testing"; tag="flap-testing-v" ;;
  *) echo "Usage: $0 [flap|console|testing] [--dry-run]" >&2; exit 1 ;;
esac

dotnet fsi scripts/publish.fsx \
  --allow-dirty \
  --fsproj "src/$name/$name.fsproj" \
  --changelog "src/$name/CHANGELOG.md" \
  --tag-prefix "$tag" \
  --solution "flap.slnx" \
  "$@"
