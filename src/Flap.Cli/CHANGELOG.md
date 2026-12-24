# Flap.Cli changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- New package `Flap.Cli`: the `flap` command for shell scripts, built on `Flap` and `Flap.Console`. This first version has the root command, its global options and the `theme` command: `--theme NAME` (env `FLAP_THEME`), `--no-color`, `--ascii`, `--width N`, and `--non-interactive` (env `FLAP_NON_INTERACTIVE`).
- Exit codes for scripts: 0 ok, 1 failure, 2 usage, 3 a prompt with no terminal and no default, 130 cancelled. Ctrl+C puts the cursor back and exits 130.
- Prompts read keys from the controlling terminal (`/dev/tty`), not stdin, so a prompt still works when data is piped in (`ls | flap choose`). With no controlling terminal (`setsid`, most CI) prompts are non-interactive. The terminal's mode is put back on exit, Ctrl+C, SIGTERM and SIGHUP. Windows still reads keys with `Console.ReadKey`, so there a piped stdin means no prompt keys yet.
- `flap theme list` prints the theme names, one per line, for scripts. `flap theme preview [NAME]` draws a sample in one theme, or in every theme when no name is given; colour follows the usual rules (`--no-color`, `NO_COLOR`, a terminal on stdout).
- Text commands: `flap panel` draws text in a box (`--title`, `--subtitle`, `--border`, `--padding`, `--expand`); `flap rule` draws a line (`--title`, `--align`); `flap banner` draws FIGlet letters (`--font`, by default the font that suits the theme); `flap style` colours text (`--fg`, `--bg`, `--bold`, `--dim`, `--italic`, `--underline`, `--inverse`, `--strike`); `flap format` prints Flap.Console markup such as `[bold red]alert[/]`; `flap list` draws one item per line (`--style` bullet, dash, star, number, alpha or roman). The text is the arguments, one per line, or else the lines on stdin. Piped output has no colour.
