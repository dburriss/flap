# Completions reference

```fsharp
Completions.generate : Shell -> Command -> string
```

`Shell` is one of `Bash`, `Zsh`, `Fish`, `PowerShell`, `Nushell`, `Elvish`. The function is pure and returns the script text.

## The `completion` subcommand

```fsharp
Command.withCompletionCommand     : Command -> Command
Command.withCompletionCommandWith : (CompletionOptions -> CompletionOptions) -> Command -> Command

CompletionOptions.named  : string -> CompletionOptions -> CompletionOptions   // default "completion"
CompletionOptions.hidden : CompletionOptions -> CompletionOptions
CompletionOptions.shells : Shell list -> CompletionOptions -> CompletionOptions
CompletionOptions.about  : string -> CompletionOptions -> CompletionOptions

Completions.install     : Shell -> Command -> string            // setup text, for `tool completion`
Completions.installWith : string -> Shell -> Command -> string  // with another subcommand name
Completions.shellName   : Shell -> string
```

`tool completion <shell>` prints `Completions.generate shell tool`; `tool completion <shell> --instructions` prints `Completions.install`. The result of `Command.tryParse` is `Error(DisplayCompletion text)` (exit code 0); `Command.parse` prints it. The subcommand has a required positional `shell` whose possible values (with descriptions) are the shell names, a `--instructions` flag, and an `Installing:` section in its help.

- The subcommand skips its parent's required args, as `subcommandNegatesRequired` does, but only for itself.
- `Command.check` reports a name clash with a subcommand of your own.
- A hidden subcommand works but is left out of help and of the candidates in generated scripts.
- Adding it changes the generated scripts of that app: they now list `completion` and its shell values. Apps that do not call it are unaffected.

### Install instructions

| Shell | Load in every session | Or install a file |
|---|---|---|
| Bash | `eval "$(tool completion bash)"` in `~/.bashrc` | `~/.local/share/bash-completion/completions/tool` |
| Zsh | `source <(tool completion zsh)` in `~/.zshrc`, after `compinit` | `_tool` in a directory on `$fpath` |
| Fish | `tool completion fish \| source` in `config.fish` | `~/.config/fish/completions/tool.fish` |
| PowerShell | `tool completion powershell \| Out-String \| Invoke-Expression` in `$PROFILE` | |
| Nushell | save to `$nu.default-config-dir/completions/tool.nu`, then `source` it in `config.nu` | |
| Elvish | `eval (tool completion elvish \| slurp)` in `~/.config/elvish/rc.elv` | |

## What is completed

| Item | Source |
|---|---|
| Subcommands (and aliases) | `Command.subcommand`, `Command.alias` |
| Options and flags (`-s`, `--long`, aliases) | `Arg` definitions, plus inherited global args |
| Option values | `Arg.possibleValues` / `Arg.possibleValue` after `--opt <TAB>` and `--opt=<TAB>` |
| Positional values | The same, at the positional's slot |
| Paths | `Arg.valueHint` |
| Runtime values | `Arg.completer`, `Arg.completerValues` |

Hidden arguments and hidden subcommands are omitted.

### Possible value descriptions

A `PossibleValue.help` is shown next to the value where the shell supports it: Zsh (`value -- description` through `compadd -d`), Elvish (the candidate's display text), Fish (`value<TAB>description`), PowerShell (the completion's tooltip) and Nushell (`{ value, description }` records). Bash has no descriptions. Hidden values and aliases are never offered, and the descriptions are collapsed to one line. A command with no descriptions generates the same script as before. With `Arg.ignoreCase`, runtime completion matches the typed prefix in any case; the static scripts leave prefix matching to the shell. Values are scoped to the subcommand (and inherited global args) they belong to.

## `Arg.valueHint`

| Hint | Completes |
|---|---|
| `AnyPath` | Files and directories |
| `FilePath` | Files |
| `DirPath` | Directories |
| `FileWithExt [ "json"; "yaml" ]` | Files with one of these extensions (given without the dot), and directories so the user can navigate |
| `Other` or unset | No path completion |

Each shell uses its native mechanism for path completion. `FileWithExt` filters by extension (case-sensitive) in Bash, Zsh, Fish, PowerShell and Elvish; Nushell has no extension filter on `extern` definitions, so it completes every file (like `FilePath`). An empty list is the same as `FilePath`. A command without `FileWithExt` generates the same scripts as before.

## Directives

```fsharp
type Directive = { NoSpace: bool; NoFileFallback: bool; KeepOrder: bool }

Arg.directive        : Directive -> Arg -> Arg
Arg.noSpace          : Arg -> Arg
Arg.noFileFallback   : Arg -> Arg
Arg.keepOrder        : Arg -> Arg
```

A directive belongs to an arg and applies to everything that arg completes: fixed values, paths and the runtime completer. (Unlike cobra's `ShellCompDirective`, a completer cannot change it per call.) Scripts of commands without directives are unchanged.

| Directive | Bash | Zsh | Fish | PowerShell | Nushell | Elvish |
|---|---|---|---|---|---|---|
| `NoSpace`: no space after the value | yes (`compopt -o nospace`) | yes (`compadd -S ''`) | no | no | no | yes (`&code-suffix=''`) |
| `NoFileFallback`: no file names when nothing matches | yes (`compopt +o default +o bashdefault`) | always (no fallback) | always, for values | always | no | always |
| `KeepOrder`: keep the given order | Bash 4.4+ (`compopt -o nosort`) | yes (`compadd -V`) | yes (`complete -k`) | always (results keep their order) | yes (`options: { sort: false }`) | no |

"Always" means the shell does that whether or not the directive is set. A shell that cannot do something ignores the directive. Bash's `compopt` only exists in Bash 4 and later; the script ignores the error on Bash 3.2.

## Per-shell notes

| Shell | Notes |
|---|---|
| Bash | `FileWithExt` filters `compgen -f` in the script |
| Zsh | `FileWithExt` is `_files -g '*.(json\|yaml)'` |
| Fish | `FileWithExt` uses a `__<name>_flap_ext` helper that filters `__fish_complete_path`. Multi-line help text is collapsed to one line |
| Elvish | Registers `edit:completion:arg-completer[name]`. The script walks the words like the Bash and Zsh ones, over data tables: subcommand transitions, value-taking options, per-option and per-positional values, path hints and directives. Needs Elvish 0.18 or newer (`set`, `var`, the `str:` module). Not verified against a running Elvish; see the changelog |
| Nushell | Emits an `export extern` per command level (and alias), `def "nu-complete ..."` completers for possible values, and `path` / `directory` types for value hints |

## Runtime completion

### Types and functions

```fsharp
type Candidate = { Value: string; Help: string option }

type CompletionContext =
    { Matches: Matches; Word: string; ArgId: string; Path: string list }

Arg.completer           : (string -> Candidate list)            -> Arg -> Arg
Arg.completerValues     : (string -> string list)               -> Arg -> Arg
Arg.completerWith       : (CompletionContext -> Candidate list) -> Arg -> Arg
Arg.completerValuesWith : (CompletionContext -> string list)    -> Arg -> Arg

CompletionContext.local     : CompletionContext -> Matches
CompletionContext.values    : string -> CompletionContext -> string list
CompletionContext.tryString : string -> CompletionContext -> string option
CompletionContext.flag      : string -> CompletionContext -> bool

Parser.parseLenient : (string -> string option) -> Command -> string list -> Matches

Complete.candidates     : string list -> Command -> Candidate list
Complete.candidatesWith : (string -> string option) -> string list -> Command -> Candidate list
Complete.envVarName : Command -> string
Complete.render     : Shell -> Candidate list -> string
Complete.respond    : (string -> string option) -> string list -> Command -> string option
Complete.tryParseShell : string -> Shell option
```

All of these are pure. `Complete.candidates` takes the words after the program name; the last element is the word being completed (`""` when the cursor follows a space). It never fails on partial or unknown input.

### What the completer receives

`Arg.completer` and `Arg.completerValues` get the partial word for the value being completed (for `--opt=par`, just `par`). `completerWith` and `completerValuesWith` get a `CompletionContext` with that word as `Word`, the arg's id as `ArgId`, the subcommand names from the root as `Path`, and `Matches`. The result is returned as is, not filtered. Static possible values (visible ones, with their descriptions) are filtered by prefix. If an arg has both, the completer is used.

### The `Matches` a completer sees

`Matches` comes from `Parser.parseLenient`, which runs the real parser over the words before the one being completed (with `--opt` `=` `value` words joined back into `--opt=value`, and the option whose value is being completed left out). It never fails:

- A word that does not parse (unknown arg, value rejected by `possibleValues`, `parser` or `validate`, too many values, an option still waiting for its value, `--help`) is skipped and the rest is kept.
- Required args, relationships (`requires`, `conflictsWith`, `requiredIfEq`, `exclusive`, groups), `subcommandRequired` and `Command.validate` are not checked.
- Environment values (`Complete.respond`, `candidatesWith`) and defaults are applied. `Complete.candidates` has no environment.
- A word that follows a skipped option is read on its own, so it may count as a positional.
- Subcommands nest as in a normal parse: `Matches.subcommand`, `CompletionContext.local`. Values are stored where the parser stores them, so a global given before the subcommand is in the root's `Matches`; `CompletionContext.values` and `tryString` search from the deepest command outwards.

### Protocol

A generated script calls the program with:

- the environment variable `<NAME>_COMPLETE` set to `bash`, `zsh`, `fish`, `powershell` or `nushell`, and
- the words after the program name up to and including the word being completed.

`<NAME>` is the command name upper-cased with every non-alphanumeric character replaced by `_` (`my-tool` becomes `MY_TOOL_COMPLETE`). Names that differ only in such characters (`my-tool`, `my_tool`) share a variable.

`Command.parse` and `Command.parseWith` print the candidates and exit with code 0 when the variable names a known shell. `Command.tryParse` is unaffected; use `Complete.respond` before it.

The shell name is matched case-insensitively. `pwsh` and `nu` are accepted as aliases. An unrecognised value is ignored and normal parsing continues.

### Output format

| Shell | Output, one candidate per line |
|---|---|
| Bash | `value` |
| Zsh, Fish, PowerShell, Nushell, Elvish | `value<TAB>description` (the description may be empty) |

Tabs and newlines inside a value or description are replaced by spaces.

### Which scripts call back

A script calls the program only for options and positionals that have a completer. Static values, flags, subcommands and paths are completed by the script itself. If no arg in the command tree has a completer, the script contains no call-back code.

### Per-shell notes

| Shell | Call-back |
|---|---|
| Bash | Runs the program with `COMP_WORDS`; handles the `--opt` `=` `value` split |
| Zsh | Runs the program with `words`; shows descriptions with `compadd -d` |
| Fish | A `__<name>_flap_dyn` helper added as the completion source; Fish reads the descriptions itself |
| PowerShell | Sets the variable for the call and removes it afterwards |
| Nushell | A `nu-complete ...` completer taking `[context: string]`; reads the output with `from tsv --no-infer` so values stay strings |
| Elvish | Sets `<NAME>_COMPLETE=elvish` around the call and splits each line at the tab |
