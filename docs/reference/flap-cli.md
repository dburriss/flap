# `flap` command reference

`flap` is the command in the `Flap.Cli` package (`dotnet tool install -g Flap.Cli`, or the `flap-<os>-<arch>` archives on the GitHub release). To use it, see [How to script with the `flap` command](../how-to/script-with-flap-cli.md).

## Where every option is listed

Each command's options, arguments and possible values are generated from the command definition, so they cannot drift from the code:

- [`flap.md`](../../tests/Flap.Cli.Tests/snapshots/docs/flap.md): the full Markdown reference, one section per command. A test pins it to the code, so it is always current. (It is a snapshot in the test project; this page does not copy it.)
- `flap docs` prints the same reference (`--format man` for a man page, `--format json` for the command tree as data); `flap <command> --help` shows one command.
- `flap completions <shell>` generates completions for bash, zsh, fish, PowerShell, Nushell and Elvish.

This page holds what the generated text cannot: the script contract, the exit codes and how the global settings combine.

## Commands

| Group | Commands | Reads | Writes to stdout |
|---|---|---|---|
| Prompts | `input`, `password`, `confirm`, `toggle` | keys from the terminal; with `--answers-from-stdin`, one answer per stdin line | the answer (`confirm`: nothing, the exit code is the answer) |
| List prompts | `choose`, `filter` | the items: arguments, else lines on stdin; keys from the terminal | the chosen item (`--multi`: one per line) |
| File prompt | `file` | the directories; keys from the terminal (stdin is not read) | the path picked (`--multi`: one per line) |
| Editor prompt | `write` | the editor; with `--answers-from-stdin`, all of stdin | the text |
| Text | `panel`, `rule`, `banner`, `style`, `format`, `list` | arguments (one per line), else lines on stdin | the drawing |
| Image | `image` | a PNG: the file named, else stdin | the drawing |
| Data | `table`, `tree`, `bar`, `sparkline`, `calendar` | stdin (`sparkline`: arguments or stdin; `calendar`: none) | the drawing (`table --select`: the picked rows) |
| Highlight | `json`, `yaml`, `markdown` | stdin | the text with syntax colour |
| Log | `log` | arguments, else each line on stdin | nothing (the line is on stderr; `--stdout` moves it) |
| Activity | `spin` | a command to run | the command's own stdout |
| | `progress` | progress lines on stdin | nothing (the bar is on stderr) |
| | `track` | stdin | stdin, line by line (the bar is on stderr) |
| Meta | `theme list`, `theme preview`, `config`, `docs`, `completions` | none | the list, sample, settings, reference or script |

Data and text commands given nothing to read from a terminal (no arguments and no pipe) exit 2 rather than wait.

## Global options and environment

The global options are accepted before or after the subcommand name.

| Option | Environment | Effect |
|---|---|---|
| `--theme NAME` | `FLAP_THEME` | The colour theme. `flap theme list` gives the names; an unknown name in the variable is ignored, in the option it is a usage error (exit 2). |
| `--no-color` | `NO_COLOR` | No colour at all. |
| `--ascii` | | Plain ASCII for box-drawing and glyphs, including ASCII spinners. |
| `--width N` | | Width in columns, a positive whole number; default the terminal's. |
| `--non-interactive` | `FLAP_NON_INTERACTIVE` | Never wait for input. |
| | `CI` | Also makes prompts non-interactive and turns off spinners and bars. |
| | `FORCE_COLOR`, `CLICOLOR`, `TERM`, `COLORTERM` | Colour level, as `Flap.Console` reads them; `TERM=dumb` means no colour and no redrawing. |
| | `VISUAL`, `EDITOR` | The editor for `write` (`VISUAL`, then `EDITOR`, then `vi`). |
| | `FLAP_CONFIG` | A config file to read after the others (see [Config files](#config-files)). |

## Config files

Read in this order, later ones winning key by key: `<config dir>/flap/config.yaml` (`~/.config/flap`, or `$XDG_CONFIG_HOME/flap`; `%APPDATA%\flap` on Windows), then `.flap.yaml` in the current directory, each also as `.yml` and `.json` (the first that exists in each place is read), then the file named by `FLAP_CONFIG`, which must exist. Keys are case-insensitive and unknown keys are ignored.

| Key | Value | Same as |
|---|---|---|
| `theme` | a theme name | `--theme` |
| `width` | a whole number of at least 1 | `--width` |
| `ascii` | `true` or `false` | `--ascii` |
| `color` | `false` turns colour off | `--no-color` |
| `clear` | `true` or `false` | `--clear` on every prompt |
| `non-interactive` | `true` or `false` | `--non-interactive` |
| `log.<level>` | a style for `flap log` (`debug`, `info`, `warn`, `error`, `fatal`) | |

Precedence: the command line, then the environment (`FLAP_THEME`, `NO_COLOR`, `FORCE_COLOR`, `FLAP_NON_INTERACTIVE`), then the files, then the defaults. A file that cannot be parsed, a value of the wrong type, an unknown theme or a missing `FLAP_CONFIG` file ends every command with exit 2 and an `error:` line for each problem (with file, line and column); `--help` and `--version` still work. `flap config` prints each setting with its value and source; `flap config --files` lists the files looked for and marks those read.

Colour is decided per stream: stdout is coloured only when it is a coloured terminal, so piped output is clean, and stderr (prompts, spinners, bars) is coloured on its own terminal. Piped output has no colour even with a theme set. The named themes are `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest` and `smiley`.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | It worked; `confirm`: yes. |
| 1 | It failed (input that does not parse, no items to choose from, an editor that failed); `confirm`: no. |
| 2 | Usage: a wrong option or argument, or nothing to read piped in from a terminal. |
| 3 | A prompt had nobody to ask (no terminal, `--non-interactive`, `FLAP_NON_INTERACTIVE`, `CI`) and no default, or `--fail-if-no-tty` was given. |
| 126 | `spin`: the command was found but could not be started. |
| 127 | `spin`: the command was not found. |
| 130 | Cancelled: Escape in a prompt, or Ctrl+C. The cursor is restored first. |
| other | `spin` exits with the command's own code (128 plus the signal number when it was stopped by a signal `flap` passed on). |

Every failure also prints one line, `error: <why>`, on stderr.

## The script contract

1. **stdout is for results.** A prompt's answer, a chosen item, a drawing from a display command, the command run by `spin`. Everything else (prompt text, spinners, bars, `error:` lines) goes to stderr, so `x=$(flap ...)` captures the result alone.
2. **Colour only for a person.** No escape codes reach a pipe or a file, and `NO_COLOR` or `--no-color` removes them from a terminal too.
3. **Never hang.** With nobody to answer, a prompt takes its default or exits 3. Stdin from a terminal with nothing to read is exit 2.
4. **Exit codes mean the same everywhere** (table above), so scripts can branch on them: `if flap confirm ...`, `case $? in 3) ...`.
5. **Stdin stays free for data.** Prompt keys are read from `/dev/tty`, so `ls | flap choose` works on macOS and Linux.

## Non-interactive prompts

A prompt is non-interactive when any of these holds: `--non-interactive`, `FLAP_NON_INTERACTIVE`, `CI`, no controlling terminal to read keys from, or no terminal on stderr to draw on (`TERM=dumb` counts as none). Data piped into stdin alone does not make it so.

| Option | On | Effect |
|---|---|---|
| `--default` | every prompt but `password` | The answer taken when nobody can be asked. |
| `--fail-if-no-tty` | every prompt | Exit 3 even when there is a default. |
| `--answers-from-stdin` | `input`, `password`, `confirm`, `toggle`, `write` | Answer from stdin even at a terminal: one line per question, an empty line takes the default; `write` takes all of stdin. Not on `choose`, `filter` and `file`. |

An answered prompt leaves one line on stderr, `✔ Question › answer` (`✘ Question · cancelled` when cancelled). `--clear`, on every prompt but `write`, erases that line too. Nothing is drawn, so nothing is erased, when the answer comes from stdin or the default.

`toggle --option LABEL` (two or more, conflicting with `--affirmative` and `--negative`) offers any number of labels and prints the chosen one; `--default` must name one of them, and with `--answers-from-stdin` each line is a whole label in any case. `confirm` stays yes/no: its answer is the exit code.

`password` never takes a default: with nobody to ask it exits 3 unless `--answers-from-stdin` is given. `confirm` without `--default` takes no when Enter is pressed, but with nobody to ask it exits 3.

## `choose` and `filter`

- An item too wide for the terminal is cut with `…`; `--wrap` continues it on more lines. A line break inside an item (possible with ITEM arguments) is shown as ` ⏎ ` (` | ` with `--ascii`); the item is printed as it is.
- `--multi`: Space toggles an item and Enter prints the chosen ones. With none chosen, Enter prints the item under the cursor, as `choose` without `--multi` would.
- `filter --fuzzy` matches as fzf's extended search does: space-separated terms that must all match; a plain term matches fuzzily, `'term` exactly, `^term` as a prefix, `term$` as a suffix, `!term` must not match. Best matches come first. Without it the filter is a plain case-insensitive substring.

## `file`

`flap file [PATH]` lists a directory (the working directory without PATH) and prints the absolute path of the file picked; `--relative` prints it relative to the working directory. When PATH is a file, its directory opens with the cursor on it.

| Key | Does |
|---|---|
| Up, Down, PgUp, PgDn, Home, End | Move. |
| Enter | Pick the row; go into a directory that cannot be picked. |
| Right | Go into the directory. |
| Left, or Backspace with no filter typed | Go up. |
| Any other character, Backspace, Ctrl+W, Ctrl+U | Edit the filter, a case-insensitive part of the name. |
| Space, Ctrl+A, Ctrl+D | With `--multi`: toggle the row, select every row in view, select none of them. |
| Escape, Ctrl+C | Cancel, exit 130. With `--multi`, Escape first clears the selection. |

- `--directory` picks directories: Enter picks one, Right goes into it, and the `.` row is the directory you are in. Files are listed only with `--file` too, and then either can be picked.
- `--multi` keeps what is selected when you move to another directory. The paths are printed in path order; with none selected, Enter takes the row under the cursor.
- `--glob PATTERN` (repeat for more) leaves out files whose name does not match; `*` is any text and `?` one character, in any case. Quote it, or the shell expands it.
- `--all` lists hidden entries: names that start with a dot, on Windows those with the hidden attribute. `--size` and `--permissions` add a column; Windows has no permissions column.
- A symlink to a directory is entered like a directory, and its paths keep the link's name. An entry that cannot be read (a broken link) is listed with the reason but cannot be picked.
- `--default PATH` is where the cursor starts and the answer with nobody to ask. A PATH or `--default` that does not exist, or a `--default` of a kind that cannot be picked, is exit 2.
- Control characters in a name are not drawn, but the path is printed as it is, one per line: a name with a line break takes two lines.

## `image`

`flap image [FILE]` draws a PNG. `--protocol` says how:

| `--protocol` | Draws |
|---|---|
| `auto` (default) | Kitty graphics when the terminal says it has them, else half-blocks. |
| `kitty` | [Kitty graphics](https://sw.kovidgoyal.net/kitty/graphics-protocol/), whatever was detected, also into a pipe and with `--no-color`. The terminal scales the image, at full resolution. |
| `blocks` | Half-block characters (`▀`), two pixels in a cell, in the colours the terminal has. |

- Without colour (a pipe, `NO_COLOR`, `--no-color`, `TERM=dumb`), or with `--ascii`, `auto` and `blocks` print one line, `[image: logo.png 640x480]`, without a frame.
- `auto` asks the terminal on stdout, and waits at most a second for the answer. If none comes it goes by `KITTY_WINDOW_ID`, `TERM` (`xterm-kitty`, `xterm-ghostty`) and `TERM_PROGRAM` (`ghostty`, `WezTerm`). A key pressed at that moment is lost.
- The terminal is not asked under `CI` or from a background job, where the variables decide, nor inside tmux, screen or Zellij, where `auto` is half-blocks. On Windows `auto` is half-blocks too.
- The image keeps its proportions and is never drawn larger than it is. It is made smaller to fit the width (`--width`), `--height N` rows, and the screen. The answer includes the size of a cell in pixels; without it a cell counts as 8 by 16.
- `--border NAME` draws a frame (the names of `panel`) and `--padding N` leaves N columns on each side.
- A file that is not a PNG, is damaged or cannot be read is exit 1. With Kitty graphics only the start of the file is checked: the terminal reads the rest, and shows nothing when it is damaged.

## `log`

`flap log [MESSAGE...]` writes one line per message to stderr (`--stdout` for stdout); with no MESSAGE each line on stdin is a message. `--level` (`-l`) is `debug`, `info` (the default), `warn`, `error` or `fatal`; `fatal` exits 1 after logging, the others 0. `--min-level LEVEL` (env `FLAP_LOG_LEVEL`) prints nothing for lower levels.

| `--format` | Line |
|---|---|
| `text` (default) | `[time] LEVEL [prefix:] message [key=value...]`; the level label is five columns wide and coloured by the theme (debug muted, info info, warn warning, error and fatal bold failure), or by the config file's `log.<level>` style (Flap.Console markup such as `bold white on red`). Plain when the stream is not a coloured terminal. |
| `logfmt` | `time=... level=info prefix=... msg=... key=value`, values quoted when they hold a space, `=` or `"`. Never coloured. |
| `json` | `{"time":"...","level":"info","prefix":"...","msg":"...","key":"value"}`, every value a string. Never coloured. |

`--prefix TEXT`, `--field KEY=VALUE` (`-f`, repeated), `--time` (local ISO 8601) and `--time-format FORMAT` (`iso`, `datetime`, `time`, `kitchen` or a .NET custom format; implies `--time`).

## Activity commands

- `spin` draws on stderr only when stderr is a terminal that can redraw, not under `CI` or `--non-interactive`. Otherwise the command runs as if `flap` were not there. While the spinner runs the command's stderr is held and written after it is cleared; `--show-output` writes it above the spinner as it comes. `--tail N` (not with `--show-output`) keeps the output instead, stderr and stdout when stdout is the terminal, and shows its last N lines under the spinner (escape codes removed, only what follows a line's last carriage return, cut to the width). On exit 0 nothing is left behind; on a failure all of the output is written to stderr after the spinner is cleared. Ctrl+C, SIGTERM and SIGHUP are passed on to the command.
- `progress` and `track` draw on the same condition. Where they do not, `progress` is silent and `track` is a plain copy.

## `table` input

The first row is the header (`--no-header` when it is not). Fields are comma separated with CSV quoting; `--tsv` splits on tabs; `--sep S` sets the separator. A space or tab separator splits on runs of whitespace. Number columns align right. Input that does not parse is exit 1.

`--select` makes it a prompt: the table is drawn on stderr (keys from the terminal), and the picked row is printed on stdout in the input's format (CSV re-quoted where needed, tabs for `--tsv`, the `--sep` separator), never the header. Up and Down move, `>` and `<` sort by the next or previous column and `r` reverses, Enter picks; `--multi` lets Space toggle rows and prints each on its own line (Enter with none chosen picks the row under the cursor). `--title TEXT`, `--height N` (rows shown, default 10), `--default ROW` (1 is the first row after the header; repeat with `--multi`), `--fail-if-no-tty` and `--clear` work as on the other prompts, and need `--select`. With nobody to ask the `--default` rows are printed, or the run exits 3.

## Platforms

`flap` is released for macOS (arm64, x64), Linux (x64, arm64) and Windows (x64). Prompt keys come from `/dev/tty` on macOS and Linux. On Windows they come from the console, so a prompt with data piped to stdin is non-interactive there (a known limitation): use `--default` or `--answers-from-stdin`.
