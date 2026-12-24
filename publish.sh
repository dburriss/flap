#!/bin/bash

# Wrapper script for the F# publish script. Each package is released independently.
#
# Usage:
#   ./publish.sh [--dryrun]            # no package given: pick one from a menu
#   ./publish.sh console [--dryrun]    # release Flap.Console (tag flap-console-vX.Y.Z)
#   ./publish.sh flap [--dryrun]       # release Flap       (tag flap-vX.Y.Z)
#   ./publish.sh testing [--dryrun]    # release Flap.Testing (tag flap-testing-vX.Y.Z)
#   ./publish.sh csharp [--dryrun]     # release Flap.CSharp  (tag flap-csharp-vX.Y.Z)
#   ./publish.sh tui [--dryrun]        # release Flap.Tui  (tag flap-tui-vX.Y.Z)
#   ./publish.sh cli [--dryrun]        # release Flap.Cli (the `flap` command; tag flap-cli-vX.Y.Z): the NuGet tool and
#                                       # the Native AOT binaries (flap-<os>-<arch>) on the GitHub Release
#   ./publish.sh plugins-dotnet [--dryrun]  # release Flap.Plugins.Dotnet (tag flap-plugins-dotnet-vX.Y.Z)
#   ./publish.sh demo [--dryrun]            # release the demo set (tag flap-demo-vX.Y.Z): the flap-demo host and
#                                            # Flap.Demo.Tui on NuGet, the prompts and ops binaries on the GitHub Release
#
# --dryrun simulates the process without making any changes to disk or git (--dry-run also works).
# --force --bump major|minor|patch releases without questions: stable, commit + tag + push. When the current version
# is a prerelease, --bump is optional (without it the release promotes it to stable). A package is required with --force.
#   ./publish.sh flap --force --bump minor
#   ./publish.sh flap --force --dryrun --bump patch    # see what it would do
# Release Flap.Console first when Flap needs a newer Flap.Console than the one on NuGet, and Flap first when
# Flap.Testing, Flap.CSharp, Flap.Tui, Flap.Cli or Flap.Plugins.Dotnet needs a newer Flap than the one on NuGet (Flap.Tui and Flap.Cli need Flap.Console too).
# Flap.CSharp is generated from Flap's API: run `dotnet run --project tools/Flap.CSharp.Gen` first if Flap's API changed
# (CI fails on stale generated code, so this is a check, not a step you can skip).
# Release order: the libraries first, then `demo` last: the host installs its plugins from NuGet and from the
# release of the same tag, and depends on the released Flap and Flap.Plugins.Dotnet. `demo` keeps the version in
# samples/Flap.Demo/Version.props and DefaultPlugins.Version (also Host.Version) in step.

set -euo pipefail

# No package (or only flags) given: choose from a menu.
package=""
if [ $# -gt 0 ] && [[ "$1" != -* ]]; then
  package="$1"
  shift
else
  for a in "$@"; do
    if [ "$a" = "--force" ]; then echo "--force needs a package: $0 <package> --force ..." >&2; exit 1; fi
  done
  package="$(dotnet fsi scripts/choose-package.fsx)" || exit 1
  [ -n "$package" ] || { echo "No package selected." >&2; exit 1; }
fi

extra=()

case "$package" in
  console) name="Flap.Console"; tag="flap-console-v"; dir="src/Flap.Console"; proj="src/Flap.Console/Flap.Console.fsproj" ;;
  flap)    name="Flap";         tag="flap-v";         dir="src/Flap";         proj="src/Flap/Flap.fsproj" ;;
  testing) name="Flap.Testing"; tag="flap-testing-v"; dir="src/Flap.Testing"; proj="src/Flap.Testing/Flap.Testing.fsproj" ;;
  csharp)  name="Flap.CSharp"; tag="flap-csharp-v"; dir="src/Flap.CSharp"; proj="src/Flap.CSharp/Flap.CSharp.csproj" ;;
  tui)     name="Flap.Tui";     tag="flap-tui-v";     dir="src/Flap.Tui";     proj="src/Flap.Tui/Flap.Tui.fsproj" ;;
  cli)     name="Flap.Cli";     tag="flap-cli-v";     dir="src/Flap.Cli";     proj="src/Flap.Cli/Flap.Cli.fsproj" ;;
  plugins-dotnet) name="Flap.Plugins.Dotnet"; tag="flap-plugins-dotnet-v"; dir="src/Flap.Plugins.Dotnet"; proj="src/Flap.Plugins.Dotnet/Flap.Plugins.Dotnet.fsproj" ;;
  demo)
    # One version, one tag and one GitHub Release for the whole demo set: Flap.Demo and Flap.Demo.Tui (NuGet) and
    # the prompts and ops binaries. The version lives in Version.props; DefaultPlugins.Version (also Host.Version)
    # and the plugins' Command.version repeat it and are rewritten with it.
    tag="flap-demo-v"; dir="samples/Flap.Demo"; proj="samples/Flap.Demo/Version.props"
    extra=(--sync-file samples/Flap.Demo/Demo.Domain/Setup/DefaultPlugins.fs --sync-pattern 'let Version = "([^"]*)"'
           --sync-file samples/Flap.Demo.Plugins/tui/Tui.Cli/Cli.fs --sync-pattern 'Command.version "([^"]*)"'
           --sync-file samples/Flap.Demo.Plugins/prompts/Prompts.Cli/Cli.fs --sync-pattern 'Command.version "([^"]*)"'
           --sync-file samples/Flap.Demo.Plugins/ops/Ops.Cli/Cli.fs --sync-pattern 'Command.version "([^"]*)"') ;;
  *) echo "Usage: $0 [console|flap|testing|csharp|tui|cli|plugins-dotnet|demo] [--dryrun] [--force --bump major|minor|patch]" >&2; exit 1 ;;
esac

dotnet fsi scripts/publish.fsx \
  --allow-dirty \
  --fsproj "$proj" \
  --changelog "$dir/CHANGELOG.md" \
  --tag-prefix "$tag" \
  --solution "flap.slnx" \
  ${extra[@]+"${extra[@]}"} \
  "$@"
