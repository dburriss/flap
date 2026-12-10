#!/bin/bash

# Wrapper script for the F# publish script. Each package is released independently.
#
# Usage:
#   ./publish.sh [--dry-run]            # no package given: pick one from a menu
#   ./publish.sh console [--dry-run]    # release Flap.Console (tag flap-console-vX.Y.Z)
#   ./publish.sh flap [--dry-run]       # release Flap       (tag flap-vX.Y.Z)
#   ./publish.sh testing [--dry-run]    # release Flap.Testing (tag flap-testing-vX.Y.Z)
#   ./publish.sh tui [--dry-run]        # release Flap.Tui  (tag flap-tui-vX.Y.Z)
#   ./publish.sh plugins-dotnet [--dry-run]  # release Flap.Plugins.Dotnet (tag flap-plugins-dotnet-vX.Y.Z)
#
# --dry-run simulates the process without making any changes to disk or git.
# Release Flap.Console first when Flap needs a newer Flap.Console than the one on NuGet, and Flap first when
# Flap.Testing, Flap.Tui or Flap.Plugins.Dotnet needs a newer Flap than the one on NuGet (Flap.Tui needs Flap.Console too).

set -euo pipefail

# No package (or only flags) given: choose from a menu.
package=""
if [ $# -gt 0 ] && [[ "$1" != -* ]]; then
  package="$1"
  shift
else
  PS3="Package to release: "
  select choice in console flap testing tui plugins-dotnet; do
    if [ -n "$choice" ]; then package="$choice"; break; fi
  done
  [ -n "$package" ] || { echo "No package selected." >&2; exit 1; }
fi

case "$package" in
  console) name="Flap.Console"; tag="flap-console-v" ;;
  flap)    name="Flap";         tag="flap-v" ;;
  testing) name="Flap.Testing"; tag="flap-testing-v" ;;
  tui)     name="Flap.Tui";     tag="flap-tui-v" ;;
  plugins-dotnet) name="Flap.Plugins.Dotnet"; tag="flap-plugins-dotnet-v" ;;
  *) echo "Usage: $0 [console|flap|testing|tui|plugins-dotnet] [--dry-run]" >&2; exit 1 ;;
esac

dotnet fsi scripts/publish.fsx \
  --allow-dirty \
  --fsproj "src/$name/$name.fsproj" \
  --changelog "src/$name/CHANGELOG.md" \
  --tag-prefix "$tag" \
  --solution "flap.slnx" \
  "$@"
