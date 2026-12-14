# prompts: an onboarding wizard

`flap-demo-prompts` is a plugin for the `flap-demo` host (`flap-demo prompts`) that also runs on its own. It shows the `Flap.Console` line-mode input: every prompt, validation, a spinner, a progress bar and non-interactive behaviour.

`wizard` (the default subcommand: `prompts` means `prompts wizard`, and `prompts --yes -o json` means `prompts wizard --yes -o json`) walks through an account setup:

| Step | Prompt |
|---|---|
| Full name | text with validation (at least 2 characters) |
| Email | text with a default derived from the name, and a parser that rejects bad addresses |
| Password | masked, asked twice, at least 8 characters and a digit; never taken from a default |
| Role | single select |
| Features | multi-select, with defaults |
| Create? | confirm |
| Provisioning | a spinner per step, then a progress bar across the chosen features |

It ends with a summary (`--output text`), or JSON or YAML (`-o json`, `-o yaml`), highlighted on a terminal and plain when piped. `ask <text|password|confirm|toggle|select|multiselect>` tries one prompt on its own.

```
dotnet run --project samples/Flap.Demo.Plugins/prompts/Prompts.Cli                       # the wizard
dotnet run --project samples/Flap.Demo.Plugins/prompts/Prompts.Cli -- --name Ada --role operator   # asks for the rest
dotnet run --project samples/Flap.Demo.Plugins/prompts/Prompts.Cli -- ask select
dotnet run --project samples/Flap.Demo.Plugins/prompts/Prompts.Cli -- -y --password s3cretpass -o json | jq .   # asks nothing
PROMPTS_PASSWORD=s3cretpass dotnet run --project samples/Flap.Demo.Plugins/prompts/Prompts.Cli -- -y
```

Prompts, spinners and bars are drawn on stderr, so stdout carries only the result. With no terminal, or `CI` set, a prompt takes its default and never waits; the password has none, so give `--password` or `PROMPTS_PASSWORD`, or the run stops with a message saying so. Ctrl+C exits 130.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Done |
| 1 | Declined (the confirmation was answered no), or an unexpected failure |
| 2 | A rejected or missing value, or invalid input (usage error) |
| 130 | Ctrl+C |

## Layout

Follows [`Flap.Architecture`](../../Flap.Architecture): `Prompts.Domain` has no Flap reference and holds the rules, the use cases and two ports as records of functions (`Ask`, `Report`); `Prompts.Cli` has a slice per command, the console adapters for the ports (`ConsolePorts.fs`) and `Deps` built once in `Program.fs`. Tests are in `tests/Flap.Demo.Prompts.Tests`: the domain with scripted answers, the CLI with scripted keys and snapshots.

## Publish

Native AOT, one file per runtime identifier:

```
dotnet publish samples/Flap.Demo.Plugins/prompts/Prompts.Cli -c Release -r osx-arm64 -o out
```

For `flap-demo plugin install gh:<owner>/<repo>` the release assets must be named so the installer can tell the OS and CPU: `flap-demo-prompts-<osx|linux|win>-<arm64|x64>`, optionally ending in `.exe`, `.zip` or `.tar.gz` (the file inside an archive is `flap-demo-prompts`).
