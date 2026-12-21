# mise: self-updating tools

Researched 2026-12-21. Source: https://mise.jdx.dev/dev-tools/self-updating-tools.html (read in full, via a subagent summary). Not verified against a real mise install.

## What it is

Guidance for authors of tools that update themselves (coding agents, editors, long-running CLIs). When mise installed the tool, the update should go through mise, not the tool's own updater.

A built-in updater either overwrites files inside `installs/<tool>/<version>/` (directory name and contents disagree) or installs a second copy mise doesn't manage. Then mise reports the old version, offers an update that is already installed, and can't verify files against the lockfile. Updating through mise respects the user's version request, `minimum_release_age` and `locked`. `auto_update` is the separate option for fully automatic updates; the steps work with or without it.

## Detecting a mise install

- Resolve the real path of the executable (for a script, the script itself, not its interpreter) and walk up the parent directories.
- `.mise.backend.toml` means the layout `installs/<tool>/<version>/`; the tool name is the `short` key.
- `.mise-install.toml` means the "identity layout"; the tool name is the `requested_as` key.
- Don't detect mise by environment variables: child processes inherit them.

## Check and install

```
mise outdated --global <tool> --json
mise upgrade --global <tool>
```

- `outdated` prints a JSON object keyed by tool name (`name`, `requested`, `current`, `bump`, `latest`, `source`). `{}` means up to date or not in the global config. `--global` ignores a project's own pin. Releases held back by `minimum_release_age` are not reported, and must not be installed another way.
- `upgrade` installs the newest version the global or system config allows and moves the global lockfile entry. It runs as if outside any project (no project config, lockfile or `[env]`). Run it with stdin closed. Progress goes to stderr, the summary to stdout, failure is a non-zero exit. Updates run one at a time; one started from another update's hook is skipped with a warning.
- The old version stays installed while a process runs from it, and for `upgrade.prune_after` afterwards.

## Moving a running session to the new version

1. `mise which <tool>` in the session's directory. If it returns the executable already running, stop. A project that pins its own version shows up here too.
2. Wait for a safe point (between turns, no tool call running) and save the session.
3. Replace the process with `mise x -- <tool> <resume args>` in the same working directory. `exec` on Unix keeps PID and terminal; Windows has no `exec`, so start a child and exit.

Start it via `mise x`, not your own path, `argv[0]` or a `PATH` lookup: with shell activation the inherited `PATH` points at the old version's directory. Guard against loops: if the version you land on is the one you left, don't switch again.

## Relevance to Flap

Mostly none for the library; a narrow case for apps.

- **Plugins:** nothing to gain. The host's `plugin install`, `upgrade` and `uninstall` own the install layout and the index, and `upgrade` re-fetches from the recorded source. A plugin with its own updater would conflict with the host's index; mise doesn't change that.
- **Apps:** only if an app built with Flap ships a self-update command and users install it through mise. No self-update feature exists in `src/Flap` today, so this is hypothetical.
- **Demo host:** if users are told to install the host with mise, the host's own update path would need the detection above. Its plugins stay under `plugin upgrade`.
- A CLI is short-lived, so the `mise x` re-exec only matters for long-running sessions. Telling the user to re-run is enough.

## Possible follow-ups (not decided)

- A short how-to in `docs/` for app authors who add a self-update command: detect mise, then run `mise outdated` and `mise upgrade`.
- A helper in Flap only once several apps need it. Nothing to build now.
