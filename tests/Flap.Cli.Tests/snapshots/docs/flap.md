# flap reference

Prompts, tables, panels and spinners for shell scripts

**Version:** `0.1.0-beta1`

## Commands

| Command | Description |
| --- | --- |
| [`flap`](#flap) | Prompts, tables, panels and spinners for shell scripts |
| [`flap theme`](#flap-theme) | List the colour themes, or preview them |
| [`flap theme list`](#flap-theme-list) | List the theme names, one per line |
| [`flap theme preview`](#flap-theme-preview) | Draw a sample in one theme, or in every theme |
| [`flap input`](#flap-input) | Ask for a line of text and print it |
| [`flap password`](#flap-password) | Ask for a secret without showing it, and print it |
| [`flap confirm`](#flap-confirm) | Ask a yes/no question: exit 0 for yes, 1 for no |
| [`flap toggle`](#flap-toggle) | Choose one of two or more labels and print it |
| [`flap choose`](#flap-choose) | Choose an item from a list (arguments, or lines on stdin) and print it |
| [`flap filter`](#flap-filter) | Type to narrow a list (arguments, or lines on stdin), then choose and print an item |
| [`flap file`](#flap-file) | Browse the directories, pick a file and print its path |
| [`flap write`](#flap-write) | Ask for multi-line text in your editor and print it |
| [`flap panel`](#flap-panel) | Draw text in a box, with an optional title and subtitle |
| [`flap rule`](#flap-rule) | Draw a line across the width, with an optional title |
| [`flap banner`](#flap-banner) | Draw text as large letters (FIGlet) |
| [`flap style`](#flap-style) | Draw text in a colour and with text attributes |
| [`flap format`](#flap-format) | Print text with Flap.Console markup, such as \[bold red\]alert\[/\] |
| [`flap list`](#flap-list) | Draw one item per line as a list |
| [`flap image`](#flap-image) | Draw a PNG image, with Kitty graphics where the terminal has them |
| [`flap table`](#flap-table) | Draw CSV from stdin as a table, or pick rows with --select |
| [`flap tree`](#flap-tree) | Draw indented lines (spaces or tabs) as a tree |
| [`flap bar`](#flap-bar) | Draw 'label value' lines as a bar chart |
| [`flap sparkline`](#flap-sparkline) | Draw numbers as a one-line sparkline |
| [`flap calendar`](#flap-calendar) | Draw a month, marking today and chosen days |
| [`flap json`](#flap-json) | Print JSON from stdin, highlighted |
| [`flap yaml`](#flap-yaml) | Print YAML from stdin, highlighted |
| [`flap markdown`](#flap-markdown) | Print Markdown from stdin, highlighted |
| [`flap pager`](#flap-pager) | Page through text: scroll, scroll sideways and search |
| [`flap log`](#flap-log) | Print a log line at a level, coloured, or as logfmt or JSON |
| [`flap spin`](#flap-spin) | Run a command under a spinner; its output and exit code are flap's |
| [`flap progress`](#flap-progress) | Draw a progress bar from the lines on stdin (N/TOTAL, N, or 42%) |
| [`flap track`](#flap-track) | Pass stdin to stdout, line by line, with a progress bar or counter on stderr |
| [`flap docs`](#flap-docs) | Print the reference for flap: Markdown (default), a man page or the command tree as JSON |
| [`flap config`](#flap-config) | Show the settings in effect and where each came from (flags, variables, config files) |
| [`flap completions`](#flap-completions) | Generate the autocompletion script for the specified shell |

## flap

Prompts, tables, panels and spinners for shell scripts

**Usage:** `flap [OPTIONS] [COMMAND]`

**Subcommands:**

| Command | Description |
| --- | --- |
| [`theme`](#flap-theme) | List the colour themes, or preview them |
| [`input`](#flap-input) | Ask for a line of text and print it |
| [`password`](#flap-password) | Ask for a secret without showing it, and print it |
| [`confirm`](#flap-confirm) | Ask a yes/no question: exit 0 for yes, 1 for no |
| [`toggle`](#flap-toggle) | Choose one of two or more labels and print it |
| [`choose`](#flap-choose) | Choose an item from a list (arguments, or lines on stdin) and print it |
| [`filter`](#flap-filter) | Type to narrow a list (arguments, or lines on stdin), then choose and print an item |
| [`file`](#flap-file) | Browse the directories, pick a file and print its path |
| [`write`](#flap-write) | Ask for multi-line text in your editor and print it |
| [`panel`](#flap-panel) | Draw text in a box, with an optional title and subtitle |
| [`rule`](#flap-rule) | Draw a line across the width, with an optional title |
| [`banner`](#flap-banner) | Draw text as large letters (FIGlet) |
| [`style`](#flap-style) | Draw text in a colour and with text attributes |
| [`format`](#flap-format) | Print text with Flap.Console markup, such as \[bold red\]alert\[/\] |
| [`list`](#flap-list) | Draw one item per line as a list |
| [`image`](#flap-image) | Draw a PNG image, with Kitty graphics where the terminal has them |
| [`table`](#flap-table) | Draw CSV from stdin as a table, or pick rows with --select |
| [`tree`](#flap-tree) | Draw indented lines (spaces or tabs) as a tree |
| [`bar`](#flap-bar) | Draw 'label value' lines as a bar chart |
| [`sparkline`](#flap-sparkline) | Draw numbers as a one-line sparkline |
| [`calendar`](#flap-calendar) | Draw a month, marking today and chosen days |
| [`json`](#flap-json) | Print JSON from stdin, highlighted |
| [`yaml`](#flap-yaml) | Print YAML from stdin, highlighted |
| [`markdown`](#flap-markdown) | Print Markdown from stdin, highlighted |
| [`pager`](#flap-pager) | Page through text: scroll, scroll sideways and search |
| [`log`](#flap-log) | Print a log line at a level, coloured, or as logfmt or JSON |
| [`spin`](#flap-spin) | Run a command under a spinner; its output and exit code are flap's |
| [`progress`](#flap-progress) | Draw a progress bar from the lines on stdin (N/TOTAL, N, or 42%) |
| [`track`](#flap-track) | Pass stdin to stdout, line by line, with a progress bar or counter on stderr |
| [`docs`](#flap-docs) | Print the reference for flap: Markdown (default), a man page or the command tree as JSON |
| [`config`](#flap-config) | Show the settings in effect and where each came from (flags, variables, config files) |
| [`completions`](#flap-completions) | Generate the autocompletion script for the specified shell |

**Options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.
- `-h, --help` — Print help
- `-V, --version` — Print version

## flap theme

List the colour themes, or preview them

**Usage:** `flap theme [OPTIONS] [COMMAND]`

**Subcommands:**

| Command | Description |
| --- | --- |
| [`list`](#flap-theme-list) | List the theme names, one per line |
| [`preview`](#flap-theme-preview) | Draw a sample in one theme, or in every theme |

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap theme list

List the theme names, one per line

**Usage:** `flap theme list [OPTIONS]`

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap theme preview

Draw a sample in one theme, or in every theme

**Usage:** `flap theme preview [OPTIONS] [<NAME>]`

**Arguments:**

- `<NAME>` — The theme to preview (default: every theme). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap input

Ask for a line of text and print it

**Usage:** `flap input [OPTIONS] [<QUESTION>]`

**Arguments:**

- `<QUESTION>` — The question to ask. Default: `Input`.

**Options:**

- `--default <TEXT>` — The answer to take on an empty answer, and with nobody to ask
- `--placeholder <TEXT>` — A hint shown while nothing is typed
- `--pattern <REGEX>` — Accept only an answer the regular expression matches as a whole (the default too)
- `--required` — Reject an empty answer
- `--fail-if-no-tty` — With nobody to ask (no terminal, --non-interactive, CI), exit 3 even when there is a default
- `--answers-from-stdin` — Read the answer from stdin, one line per question, instead of asking
- `--clear` — Erase the prompt once it is answered, instead of leaving the question and answer on screen
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap password

Ask for a secret without showing it, and print it

**Usage:** `flap password [OPTIONS] [<QUESTION>]`

**Arguments:**

- `<QUESTION>` — The question to ask. Default: `Password`.

**Options:**

- `--confirm` — Ask a second time and require both answers to match
- `--required` — Reject an empty answer
- `--fail-if-no-tty` — With nobody to ask (no terminal, --non-interactive, CI), exit 3 even when there is a default
- `--answers-from-stdin` — Read the answer from stdin, one line per question, instead of asking
- `--clear` — Erase the prompt once it is answered, instead of leaving the question and answer on screen
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap confirm

Ask a yes/no question: exit 0 for yes, 1 for no

**Usage:** `flap confirm [OPTIONS] [<QUESTION>]`

**Arguments:**

- `<QUESTION>` — The question to ask. Default: `Are you sure?`.

**Options:**

- `--default <ANSWER>` — The answer Enter takes and the answer with nobody to ask; without it Enter means no and nobody to ask exits 3. Possible values: `yes`, `no`.
- `--fail-if-no-tty` — With nobody to ask (no terminal, --non-interactive, CI), exit 3 even when there is a default
- `--answers-from-stdin` — Read the answer from stdin, one line per question, instead of asking
- `--clear` — Erase the prompt once it is answered, instead of leaving the question and answer on screen
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap toggle

Choose one of two or more labels and print it

**Usage:** `flap toggle [OPTIONS] [<QUESTION>]`

**Arguments:**

- `<QUESTION>` — The question to ask. Default: `Are you sure?`.

**Options:**

- `--affirmative <LABEL>` — The first label. Default: `Yes`.
- `--negative <LABEL>` — The second label. Default: `No`.
- `--option <LABEL>` — A label to choose from; repeat it for two or more (instead of --affirmative and --negative)
- `--default <LABEL>` — The label highlighted first, and the answer with nobody to ask
- `--fail-if-no-tty` — With nobody to ask (no terminal, --non-interactive, CI), exit 3 even when there is a default
- `--answers-from-stdin` — Read the answer from stdin, one line per question, instead of asking
- `--clear` — Erase the prompt once it is answered, instead of leaving the question and answer on screen
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap choose

Choose an item from a list (arguments, or lines on stdin) and print it

**Usage:** `flap choose [OPTIONS] [<ITEM>]...`

**Arguments:**

- `<ITEM>...` — The items to choose from (default: the lines on stdin)

**Options:**

- `--header <TEXT>` — The question shown above the list. Default: `Choose`.
- `--multi` — Choose any number of items: Space toggles one, Enter confirms (with none chosen, the item under the cursor); each is printed on its own line
- `--limit <N>` — With --multi, the most items that can be chosen
- `--height <N>` — How many rows of the list to show at once (default: 7)
- `--default <ITEM>` — The item the cursor starts on, and the answer with nobody to ask; with --multi, repeat it for each item that starts selected
- `--wrap` — Show an item too wide for the terminal on several lines instead of cutting it short
- `--fail-if-no-tty` — With nobody to ask (no terminal, --non-interactive, CI), exit 3 even when there is a default
- `--clear` — Erase the prompt once it is answered, instead of leaving the question and answer on screen
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap filter

Type to narrow a list (arguments, or lines on stdin), then choose and print an item

**Usage:** `flap filter [OPTIONS] [<ITEM>]...`

**Arguments:**

- `<ITEM>...` — The items to choose from (default: the lines on stdin)

**Options:**

- `--header <TEXT>` — The question shown above the list. Default: `Filter`.
- `--multi` — Choose any number of items: Space toggles one, Enter confirms (with none chosen, the item under the cursor); each is printed on its own line
- `--limit <N>` — With --multi, the most items that can be chosen
- `--height <N>` — How many rows of the list to show at once (default: 7)
- `--default <ITEM>` — The item the cursor starts on, and the answer with nobody to ask; with --multi, repeat it for each item that starts selected
- `--wrap` — Show an item too wide for the terminal on several lines instead of cutting it short
- `--fuzzy` — Match as fzf does: space-separated terms that must all match, fuzzily, or 'exact, ^prefix, suffix$ and !not; best match first
- `--fail-if-no-tty` — With nobody to ask (no terminal, --non-interactive, CI), exit 3 even when there is a default
- `--clear` — Erase the prompt once it is answered, instead of leaving the question and answer on screen
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap file

Browse the directories, pick a file and print its path

**Usage:** `flap file [OPTIONS] [<PATH>]`

**Arguments:**

- `<PATH>` — The directory to start in, or a file to start on (default: the working directory)

**Options:**

- `--file` — Pick files (the default without --directory; give both to pick either)
- `--directory` — Pick directories: Enter picks one, Right goes into it, and '.' is the directory you are in. Files are left out unless --file is given too
- `--all` — Show hidden entries too
- `--multi` — Pick any number of paths, also from several directories: Space toggles one, Enter confirms (with none selected, the row under the cursor); each is printed on its own line
- `--glob <PATTERN>` — Show only files whose name matches: \* is any text, ? any one character, case ignored; repeat it for more patterns. Directories always show
- `--header <TEXT>` — The question shown above the list (default: 'Choose a file', or 'Choose a directory' with --directory)
- `--height <N>` — How many rows of the list to show at once (default: 10)
- `--size` — Show the size of files
- `--permissions` — Show the permissions, as in ls -l (nothing on Windows)
- `--relative` — Print paths relative to the working directory, instead of absolute ones
- `--default <PATH>` — The path the cursor starts on, and the answer with nobody to ask; with --multi, repeat it for each path that starts selected
- `--fail-if-no-tty` — With nobody to ask (no terminal, --non-interactive, CI), exit 3 even when there is a default
- `--clear` — Erase the prompt once it is answered, instead of leaving the question and answer on screen
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap write

Ask for multi-line text in your editor and print it

**Usage:** `flap write [OPTIONS] [<QUESTION>]`

**Arguments:**

- `<QUESTION>` — The question to ask. Default: `Text`.

**Options:**

- `--default <TEXT>` — The text the editor starts with, and the answer with nobody to ask
- `--extension <EXT>` — The temp file's extension (md or .md), so the editor picks the right syntax. Default: `.txt`.
- `--fail-if-no-tty` — With nobody to ask (no terminal, --non-interactive, CI), exit 3 even when there is a default
- `--answers-from-stdin` — Take all of stdin, up to its end, as the answer, instead of opening the editor
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap panel

Draw text in a box, with an optional title and subtitle

**Usage:** `flap panel [OPTIONS] [<TEXT>]...`

**Arguments:**

- `<TEXT>...` — The text, one argument per line (default: the lines on stdin)

**Options:**

- `--title <TEXT>` — Text set into the top edge
- `--subtitle <TEXT>` — Text set into the bottom edge
- `--border <NAME>` — The frame (default: rounded). Possible values: `rounded`, `heavy`, `double`, `minimal`, `horizontal`.
- `--padding <N>` — Spaces between the text and the frame on each side (default: 1)
- `--expand` — Draw the panel as wide as the terminal, not only as wide as its text
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap rule

Draw a line across the width, with an optional title

**Usage:** `flap rule [OPTIONS]`

**Options:**

- `--title <TEXT>` — Text set into the line
- `--align <SIDE>` — Where the title sits on the line (default: centre). Possible values: `left`, `centre`, `right`.
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap banner

Draw text as large letters (FIGlet)

**Usage:** `flap banner [OPTIONS] [<TEXT>]...`

**Arguments:**

- `<TEXT>...` — The text, one argument per line (default: the lines on stdin)

**Options:**

- `--font <NAME>` — The FIGlet font (default: the one that suits the theme). Possible values: `standard`, `small`, `mini`, `digital`, `lean`, `big`, `script`, `slant`, `banner`.
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap style

Draw text in a colour and with text attributes

**Usage:** `flap style [OPTIONS] [<TEXT>]...`

**Arguments:**

- `<TEXT>...` — The text, one argument per line (default: the lines on stdin)

**Options:**

- `--fg <COLOUR>` — Foreground colour: a name, hex (#ff8800) or ansi256:N
- `--bg <COLOUR>` — Background colour: a name, hex (#ff8800) or ansi256:N
- `--bold` — Bold text
- `--dim` — Dimmed text
- `--italic` — Italic text
- `--underline` — Underlined text
- `--inverse` — Swap the foreground and background
- `--strike` — Struck-through text
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap format

Print text with Flap.Console markup, such as \[bold red\]alert\[/\]

**Usage:** `flap format [OPTIONS] [<TEXT>]...`

**Arguments:**

- `<TEXT>...` — The text, one argument per line (default: the lines on stdin)

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap list

Draw one item per line as a list

**Usage:** `flap list [OPTIONS] [<TEXT>]...`

**Arguments:**

- `<TEXT>...` — The text, one argument per line (default: the lines on stdin)

**Options:**

- `--style <STYLE>` — The marker: bullet (default), dash, star, number, alpha or roman. Possible values: `bullet`, `dash`, `star`, `number`, `alpha`, `roman`.
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap image

Draw a PNG image, with Kitty graphics where the terminal has them

**Usage:** `flap image [OPTIONS] [<FILE>]`

**Arguments:**

- `<FILE>` — The PNG image (default: read it from stdin)

**Options:**

- `--height <N>` — The most rows the image takes, without the frame (default: what fits the screen)
- `--border <NAME>` — Draw a frame around the image (default: none). Possible values: `rounded`, `heavy`, `double`, `minimal`, `horizontal`.
- `--padding <N>` — Spaces on each side of the image, inside the frame (default: 0)
- `--protocol <NAME>` — How to draw: auto (default) asks the terminal, kitty is for Kitty graphics even when they are not detected or stdout is a pipe, blocks is for half-block characters. Possible values: `auto`, `kitty`, `blocks`.
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap table

Draw CSV from stdin as a table, or pick rows with --select

**Usage:** `flap table [OPTIONS]`

**Options:**

- `--tsv` — Fields are separated by tabs, not commas
- `--sep <S>` — The field separator (default: comma). A space or tab splits on runs of whitespace; one character may quote fields, as in CSV
- `--no-header` — The first row is data, not column names
- `--border <NAME>` — The frame (default: rounded). Possible values: `rounded`, `heavy`, `double`, `minimal`, `horizontal`, `none`.
- `--select` — Pick a row (drawn on stderr, keys from the terminal) and print it on stdout in the input's format
- `--multi` — With --select, pick any number of rows: Space toggles one, Enter prints them, one per line
- `--title <TEXT>` — With --select, the question shown above the table. Default: `Choose a row`.
- `--height <N>` — With --select, how many rows to show at once (default: 10)
- `--default <ROW>` — With --select, the row (1 is the first after the header) the cursor starts on, and the answer with nobody to ask; repeat it with --multi
- `--fail-if-no-tty` — With nobody to ask (no terminal, --non-interactive, CI), exit 3 even when there is a default
- `--clear` — Erase the prompt once it is answered, instead of leaving the question and answer on screen
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap tree

Draw indented lines (spaces or tabs) as a tree

**Usage:** `flap tree [OPTIONS] [<LINE>]...`

**Arguments:**

- `<LINE>...` — The indented lines, one argument per line (default: the lines on stdin)

**Options:**

- `--guide <NAME>` — The guide lines (default: unicode). Possible values: `unicode`, `rounded`, `heavy`, `double`, `compact`, `ascii`.
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap bar

Draw 'label value' lines as a bar chart

**Usage:** `flap bar [OPTIONS] [<LINE>]...`

**Arguments:**

- `<LINE>...` — Lines of 'label value', 'label,value' or label and value split by a tab (default: the lines on stdin)

**Options:**

- `--title <TEXT>` — A line above the chart
- `--max <N>` — The value a full bar stands for (default: the largest value)
- `--vertical` — Draw columns growing up, not bars across
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap sparkline

Draw numbers as a one-line sparkline

**Usage:** `flap sparkline [OPTIONS] [<N>]...`

**Arguments:**

- `<N>...` — The numbers, separated by spaces or commas (default: those on stdin, spaces, commas or lines)

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap calendar

Draw a month, marking today and chosen days

**Usage:** `flap calendar [OPTIONS]`

**Options:**

- `--month <YYYY-MM>` — The month to draw (default: the current month)
- `--highlight <YYYY-MM-DD>` — A day to mark, shown as \[ \]; repeat for several
- `--week-start <DAY>` — The day a week starts on (default: monday). Possible values: `monday`, `sunday`.
- `--week-numbers` — Show ISO week numbers
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap json

Print JSON from stdin, highlighted

**Usage:** `flap json [OPTIONS]`

**Options:**

- `--pretty` — Lay the JSON out with two spaces per level, one value per line
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap yaml

Print YAML from stdin, highlighted

**Usage:** `flap yaml [OPTIONS]`

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap markdown

Print Markdown from stdin, highlighted

**Usage:** `flap markdown [OPTIONS]`

**Options:**

- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap pager

Page through text: scroll, scroll sideways and search

Shows the text full screen, reading keys from the terminal, so it can be piped in. Arrows, PgUp/PgDn, Home/End and h/j/k/l scroll; / searches (case is ignored unless the pattern has a capital), n and N go to the next and previous match (the current one in the accent colour, the others in inverse); q quits. Long lines scroll sideways unless --wrap is given. When stdout is not a terminal, the text is printed as it is.

**Usage:** `flap pager [OPTIONS] [<TEXT>]...`

**Arguments:**

- `<TEXT>...` — The text, one argument per line (default: the lines on stdin)

**Options:**

- `--wrap` — Wrap long lines instead of scrolling sideways
- `-n, --line-numbers` — Number the lines
- `--search <PATTERN>` — Start at the first match of PATTERN (case is ignored unless it has a capital letter)
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap log

Print a log line at a level, coloured, or as logfmt or JSON

**Usage:** `flap log [OPTIONS] [<MESSAGE>]...`

**Arguments:**

- `<MESSAGE>...` — The message, its words joined with spaces (default: every line on stdin is a message)

**Options:**

- `-l, --level <LEVEL>` — The level of the line; fatal exits 1 after logging. Default: `info`. Possible values: `debug`, `info`, `warn`, `error`, `fatal`.
- `--prefix <TEXT>` — A prefix before the message, such as the script's name
- `-f, --field <KEY=VALUE>` — A field after the message; repeat it for more
- `--time` — Start the line with the local time (ISO 8601; see --time-format)
- `--time-format <FORMAT>` — The time's format, giving --time: iso, datetime, time, kitchen, or a .NET format such as 'HH:mm:ss.fff'
- `--format <FORMAT>` — text for people (coloured on a terminal), logfmt or json for machines. Default: `text`. Possible values: `text`, `logfmt`, `json`.
- `--min-level <LEVEL>` — Print nothing for a line below this level (still exit 0). Env: `FLAP_LOG_LEVEL`. Possible values: `debug`, `info`, `warn`, `error`, `fatal`.
- `--stdout` — Write to stdout instead of stderr
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap spin

Run a command under a spinner; its output and exit code are flap's

**Usage:** `flap spin [OPTIONS] <COMMAND>...`

**Arguments:**

- `<COMMAND>...` — The command and its arguments; put -- before it when it has flags of its own. *Required.*

**Options:**

- `--title <TEXT>` — The text beside the spinner (default: the command line)
- `--spinner <NAME>` — The spinner's frames (ASCII ones with --ascii). Default: `dots`. Possible values: `dots`, `dots2`, `dots3`, `line`, `arrow`, `ascii`, `simpleDots`, `balloon`, `bounce`, `star`, `grow`, `toggle`, `arc`, `circle`, `pipe`, `moon`.
- `--show-output` — Show the command's stderr above the spinner as it comes, instead of after it ends
- `--tail <N>` — Show the last N lines of the command's output under the spinner; cleared when it succeeds, all of it printed when it fails
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap progress

Draw a progress bar from the lines on stdin (N/TOTAL, N, or 42%)

**Usage:** `flap progress [OPTIONS]`

**Options:**

- `--total <N>` — The total, for lines that are just a count (N)
- `--template <TEMPLATE>` — The line to draw, with {msg} {bar} {bar:30} {percent} {pos} {len} {eta} {elapsed} {rate} {spinner} and \[dim\]markup\[/\] (e.g. '{msg} {bar} {pos}/{len} eta {eta}')
- `--title <TEXT>` — The text beside the bar
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap track

Pass stdin to stdout, line by line, with a progress bar or counter on stderr

**Usage:** `flap track [OPTIONS]`

**Options:**

- `--total <N>` — The number of lines expected: draws a bar with the time left (default: a counter and rate)
- `--title <TEXT>` — The text beside the bar (default: lines)
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap docs

Print the reference for flap: Markdown (default), a man page or the command tree as JSON

**Usage:** `flap docs [OPTIONS]`

**Options:**

- `--format <FORMAT>` — markdown: one Markdown document (default); man: a man page; json: the command tree as JSON. Possible values: `markdown`, `man`, `json`.
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap config

Show the settings in effect and where each came from (flags, variables, config files)

**Usage:** `flap config [OPTIONS]`

**Options:**

- `--files` — List the config files looked for, in the order they are read, and which exist
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.

## flap completions

Generate the autocompletion script for the specified shell

Installing:
  bash:
    # Bash: add this line to ~/.bashrc to load the completions in every session
    eval "$(flap completions bash)"

\# or install the script once (needs the bash-completion package)
    mkdir -p ~/.local/share/bash-completion/completions
    flap completions bash \> ~/.local/share/bash-completion/completions/flap

zsh:
    # Zsh: add this line to ~/.zshrc, after compinit, to load the completions in every session
    source \<(flap completions zsh)

\# or install the script into a directory on your $fpath (and run compinit)
    mkdir -p ~/.zfunc
    flap completions zsh \> ~/.zfunc/\_flap
    # then add to ~/.zshrc before compinit:  fpath=(~/.zfunc $fpath)

fish:
    # Fish: install the script once
    mkdir -p ~/.config/fish/completions
    flap completions fish \> ~/.config/fish/completions/flap.fish

\# or add this line to ~/.config/fish/config.fish
    flap completions fish \| source

powershell:
    # PowerShell: add this line to your profile (open it with: notepad $PROFILE)
    flap completions powershell \| Out-String \| Invoke-Expression

nushell:
    # Nushell: save the script, then load it from your config (open it with: config nu)
    mkdir ($nu.default-config-dir \| path join completions)
    flap completions nushell \| save -f ($nu.default-config-dir \| path join completions flap.nu)
    # add to config.nu:
    source ($nu.default-config-dir \| path join completions flap.nu)

elvish:
    # Elvish: add this line to ~/.config/elvish/rc.elv (open it with: vi ~/.config/elvish/rc.elv)
    eval (flap completions elvish \| slurp)

**Usage:** `flap completions [OPTIONS] <SHELL>`

**Arguments:**

- `<SHELL>` — The shell to generate the script for. *Required.*
  - `bash`: Bash 4.1 or newer
  - `zsh`: Zsh
  - `fish`: Fish
  - `powershell`: PowerShell 5.1 or newer, and pwsh
  - `nushell`: Nushell
  - `elvish`: Elvish 0.18 or newer

**Options:**

- `--instructions` — Print how to install the script instead of the script
- `-h, --help` — Print help

**Inherited options:**

- `--theme <NAME>` — The colour theme of the output (env FLAP\_THEME; an unknown name there is ignored). Possible values: `default`, `cyberpunk`, `winter`, `vampire`, `coffee`, `sand`, `harvest`, `smiley`.
- `--no-color` — Print no colour (the same as NO\_COLOR)
- `--ascii` — Draw with ASCII characters only, for terminals without Unicode
- `--width <N>` — The width in columns (default: the terminal's)
- `--non-interactive` — Never wait for input: use each prompt's --default, or exit 3 when there is none. Env: `FLAP_NON_INTERACTIVE`.
