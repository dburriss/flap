# How to script with the `flap` command

`flap` is a command for shell scripts: prompts, tables, panels, spinners and progress bars, so a bash or zsh script can ask and draw without a library. It is built on `Flap` and `Flap.Console`, and is a separate package, `Flap.Cli`. Every option and exit code is in the [`flap` command reference](../reference/flap-cli.md).

The rule that makes it work in a pipeline: **stdout carries only results, everything drawn goes to stderr.** `branch=$(flap choose ...)` captures the answer and nothing else.

## Install

As a .NET tool (needs the .NET 10 runtime):

```sh
dotnet tool install -g Flap.Cli
flap --version
```

Or download a Native AOT binary (no runtime needed) from the [GitHub release](https://github.com/dburriss/flap/releases) tagged `flap-cli-vX.Y.Z`: `flap-osx-arm64.tar.gz`, `flap-osx-x64.tar.gz`, `flap-linux-x64.tar.gz`, `flap-linux-arm64.tar.gz`, or `flap-win-x64.zip`. Each holds one file, `flap` (`flap.exe`):

```sh
tar -xzf flap-linux-x64.tar.gz
sudo mv flap /usr/local/bin/
```

Optionally add completions: `eval "$(flap completions bash)"` (`flap completions zsh --instructions` says how to install the script for another shell).

## Pick a git branch

The list comes in on stdin; the keys are read from the terminal, so the pipe does not get in the way (macOS and Linux):

```sh
branch=$(git branch --format='%(refname:short)' | flap choose --header "Switch to" --default main)
git switch "$branch"
```

`flap filter` is the same with typing to narrow the list, handy for long lists; add `--fuzzy` to type as in fzf (`feat !wip` finds branches like `feature/login` without `wip`). `--multi` lets Space select several items; each is printed on its own line, and Enter with none selected takes the item under the cursor. Long items are cut to fit; `--wrap` shows them in full.

## Pick a file

`flap file` browses from the working directory, or from the one you give it, and prints the absolute path:

```sh
file=$(flap file src --glob '*.fs') && "$EDITOR" "$file"
```

Left goes up, Right or Enter goes into a directory, and typing narrows the list. `--directory` picks a directory instead (Enter picks it, Right goes into it), `--multi` picks several files, also from different directories, and `--relative` prints paths relative to the working directory.

## Confirm a deploy

`confirm` prints nothing and exits 0 for yes, 1 for no, so it works in `if`:

```sh
if flap confirm "Deploy to production?" --default no; then
  ./deploy.sh
else
  echo "Skipped" >&2
fi
```

With nobody to answer (see [CI usage](#use-it-in-ci)) it takes `--default`, which here is no.

## Ask a question with more than two answers

`confirm` is yes or no because its answer is the exit code, and codes 2, 3 and 130 already mean usage error, nobody to ask and cancelled. For more answers, give `toggle` an `--option` per label; it prints the chosen one:

```sh
case "$(flap toggle "The tests failed. Now what?" --option Retry --option Skip --option Abort --default Abort)" in
  Retry) make test ;;
  Skip)  echo "skipping tests" >&2 ;;
  Abort) exit 1 ;;
esac
```

Left and Right move the highlight (it wraps around), Enter takes it, and a letter that starts only one label takes that label at once (`s` for Skip). For a long list, use `choose`.

Once answered, a prompt leaves one line in the scrollback, `✔ Deploy to production? › Yes`, so the log of a run shows what was chosen. Add `--clear` to any prompt to erase it instead and leave nothing behind.

## Put a spinner around a build

```sh
flap spin --title "Building" -- dotnet build -c Release
echo "build exited with $?"
```

`spin` exits with the command's exit code. Put `--` before the command when it has flags of its own. The command's stdout is `flap`'s stdout, byte for byte, so `version=$(flap spin -- ./get-version.sh)` works. Its stderr is held until the spinner is cleared, so error messages are not garbled; add `--show-output` to see it as it comes. A command that is not found exits 127, one that cannot be started 126.

To see that a long command is alive without filling the screen, `--tail N` shows its last N lines under the spinner:

```sh
flap spin --tail 5 --title "Installing" -- npm ci
```

When the command succeeds the tail is cleared with the spinner and nothing is left behind. When it fails, all of its output is printed, so the error is there to read. Captured stdout (`x=$(flap spin --tail 3 -- cmd)`) is not tailed: it stays the data.

## Draw a table from CSV or command output

CSV is the default; the first row is the header:

```sh
printf 'name,qty\nwidget,3\ngadget,12\n' | flap table
```

```text
╭────────┬─────╮
│ name   │ qty │
├────────┼─────┤
│ widget │   3 │
│ gadget │  12 │
╰────────┴─────╯
```

For the output of another command, split on whitespace with `--sep ' '` (runs of spaces collapse into one separator) and say there is no header row if there isn't one:

```sh
ls -l | tail -n +2 | flap table --sep ' ' --no-header
```

`--tsv` splits on tabs; `--border none|minimal|heavy|...` changes the frame.

### Pick a row

`--select` turns the table into a prompt and prints the row you pick, in the same format it came in, so the fields are easy to split:

```sh
row=$(kubectl get pods --no-headers -o custom-columns=NAME:.metadata.name,STATUS:.status.phase \
  | flap table --sep ' ' --no-header --select --title "Which pod?")
pod=${row%% *}
```

`--multi` picks several (one per line). With nobody to ask it takes `--default ROW`, or exits 3.

## Show progress for a loop

`track` copies stdin to stdout and counts the lines on stderr, like `pv` for lines:

```sh
find . -name '*.log' | flap track --total 200 --title files | xargs gzip
```

`progress` draws a bar from progress lines (`N/TOTAL`, `N` with `--total`, or `42%`) and prints nothing on stdout, for a loop you write yourself:

```sh
files=(*.png)
for i in "${!files[@]}"; do
  convert "${files[$i]}" "out/${files[$i]%.png}.jpg"
  echo "$((i + 1))/${#files[@]}"
done | flap progress --title converting
```

Both draw only when stderr is a terminal that can redraw. In a log (or under `CI`) `progress` shows nothing and `track` is a plain copy, so the same script is clean there.

## Show an image

`flap image` draws a PNG: with Kitty graphics in terminals that have them (Kitty, Ghostty, WezTerm), and in coloured half-block characters elsewhere.

```sh
flap image logo.png
flap image logo.png --height 10 --border rounded --padding 2
curl -s https://example.com/chart.png | flap image
```

In a log or a pipe it prints `[image: logo.png 640x480]` instead. If the terminal is not recognised, add `--protocol kitty`. For other formats convert first: `magick photo.jpg png:- | flap image`.

## Log what a script is doing

`flap log` writes levelled lines to stderr, coloured on a terminal and plain in a log file:

```sh
flap log --prefix deploy "starting"
flap log -l warn --prefix deploy -f disk=/var -f used=91% "disk is filling up"
flap log -l fatal "cannot reach the cluster"     # exits 1, so `|| exit` is not needed with set -e
```

Pipe a command's output through it to give every line a level: `make 2>&1 | flap log -l debug`. Set `FLAP_LOG_LEVEL=warn` to hide the chatter, `--format logfmt` or `--format json` when a machine reads the log, and `log.warn: bold yellow` (any level) in a [config file](#keep-your-settings-in-a-config-file) for your own colours.

## Page through long output

`flap pager` shows text full screen: the arrows, PgUp/PgDn, Home/End and `h` `j` `k` `l` scroll, `/` searches (case is ignored unless the pattern has a capital), `n` and `N` go to the next and previous match (the current one is in the accent colour, the others in inverse), and `q` quits. Long lines scroll sideways, so logs and tables keep their shape; `--wrap` wraps them instead.

```sh
git log --stat | flap pager
flap pager --line-numbers --search ERROR < build.log
kubectl get pods -A -o wide | flap pager       # wide output: Left/Right, or the sideways wheel
```

The keys come from the terminal, so the text can be piped in. When stdout is not a terminal (`flap pager < file > copy`), or there is no terminal to read keys from, the text is printed as it is.

## Use it in CI

With no terminal, under `CI`, with `--non-interactive` or with `FLAP_NON_INTERACTIVE=1`, a prompt never waits:

- With a `--default` it prints that default (`confirm` exits by it).
- Without one it exits **3** with a one-line `error:` on stderr. `--fail-if-no-tty` makes it exit 3 even when there is a default, for questions that must not be guessed.
- `password` never takes a default; pipe the secret in with `--answers-from-stdin`.

```sh
region=$(flap input "Region" --default eu-west-1)    # CI: eu-west-1; at a terminal: asks

flap confirm "Delete the stack?" --fail-if-no-tty
case $? in
  0) delete_stack ;;
  1) echo "kept" ;;
  3) echo "refusing to delete without an explicit answer" >&2; exit 1 ;;
esac
```

To answer from a script instead of a person, `--answers-from-stdin` reads one line per question (an empty line takes the default):

```sh
echo "staging" | flap input "Environment" --answers-from-stdin
```

It is not on `choose` and `filter` (stdin is their list); `write` takes all of stdin as the answer. Exit 130 means the user cancelled (Escape or Ctrl+C), so a script can stop quietly:

```sh
name=$(flap input "Name") || { [ $? -eq 130 ] && exit 130; echo "no name" >&2; exit 1; }
```

## Theme it, and turn colour off

```sh
flap theme list                     # the names, one per line
flap theme preview cyberpunk        # a sample in one theme
export FLAP_THEME=winter            # for every flap call in this shell
flap panel --title Done "All good" --theme sand
```

Colour is drawn only on a terminal. Piped output has none, and `NO_COLOR=1` or `--no-color` turns it off everywhere (a `cat -v` of the output shows no escapes). `--ascii` swaps box-drawing characters and glyphs for plain ASCII, and `--width 100` fixes the width, which makes a script's output the same everywhere.

## Keep your settings in a config file

Put the settings you always want in `~/.config/flap/config.yaml`, and the ones a project wants in `.flap.yaml` next to its scripts:

```yaml
theme: winter
width: 100
ascii: false
color: true            # false is the same as --no-color
clear: true            # every prompt erases itself once answered
non-interactive: false
log:
  warn: bold yellow
  error: bold white on red
```

The project file wins over yours, key by key, and `FLAP_CONFIG=path/to/file.yaml` names one more file read last (CI can point it at its own). JSON (`config.json`, `.flap.json`) works too. Flags and variables still win over every file, so `--theme sand` or `FLAP_THEME=sand` overrides `theme: winter`.

When a setting is not what you expect, ask where it came from:

```sh
flap config            # each setting, its value and its source (a flag, a variable, a file:line:col, the default)
flap config --files    # the files looked for, in order, and which were read
```

A file that cannot be read stops every command with exit 2 and says what is wrong and where (`.flap.yaml:2:8`). Unknown keys are ignored.

## Know the limits

- Prompts read their keys from `/dev/tty`. On Windows keys come from the console, so with data piped to stdin the prompt counts as non-interactive: use `--default` or `--answers-from-stdin` there.
- With no controlling terminal at all (`setsid`, most CI) prompts are non-interactive, and `flap pager` prints its text.
- `flap pager` needs a Unix terminal: on Windows it prints its text.
