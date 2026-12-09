# Flap.TuiSpike

A throwaway program for trying `Flap.Tui` by hand in a real terminal. It is not a model for an application: it began as a spike and keeps a few keys that crash on purpose, to check that the terminal is always handed back.

It has no `--help`. It reads four flags and ignores anything else, so `--help` (or any unknown argument) just starts the default list screen.

## Run it

```sh
dotnet run --project samples/Flap.TuiSpike -- <flags>
```

or the Native AOT binary, which is what the restore checks were made against:

```sh
dotnet publish samples/Flap.TuiSpike -c Release -r osx-arm64
samples/Flap.TuiSpike/bin/Release/net10.0/osx-arm64/publish/Flap.TuiSpike <flags>
```

It needs a terminal on stdin and stdout; piped, it fails with a message and exits 2.

## Flags

A screen flag chooses what is shown. `--inline` and `--mouse` combine with any of them.

| Flags | What you get |
|---|---|
| *(none)* | The **list** screen: a `TextInput` filter above a `Picker` of 200 items (some with wide text and glyphs), with a one-second tick counter in the footer. |
| `--table` | The **table** screen: the filter above a `TableView` of 200 rows. One long name is at row 150, so the test is that column widths do not change as you scroll or filter. |
| `--tabs` | The **tabs** screen: a `Tabs` bar (List, Table) above the list and the table, one filter box for both. |
| `--inline` | Draw below the current line in the normal screen instead of the alternate screen. What is drawn stays in the scrollback when you quit. |
| `--mouse` | Ask the terminal for mouse reports (alternate screen only). Only `--tabs` uses them; on the other screens they are switched on and ignored. |

If both `--tabs` and `--table` are given, `--tabs` wins.

Examples:

```sh
dotnet run --project samples/Flap.TuiSpike                          # list
dotnet run --project samples/Flap.TuiSpike -- --table               # table
dotnet run --project samples/Flap.TuiSpike -- --tabs                # tabs, keyboard only
dotnet run --project samples/Flap.TuiSpike -- --tabs --mouse        # tabs, with the mouse
dotnet run --project samples/Flap.TuiSpike -- --inline              # list, inline
```

`--inline --mouse` is the same as `--inline`: the mouse is ignored inline.

## Keys

Common to all screens: type to filter (the filter has focus at the start), Enter moves focus to the list or table, Tab moves focus, Up, Down, PageUp, PageDown, Home and End move the cursor, Esc clears the filter, Ctrl+C quits.

- **List and table:** Enter in the list selects the row (shown in the footer). `/` or Tab goes back to the filter. With the list focused, `q` quits and `j` and `k` move.
- **Tabs:** Tab cycles the focus filter, bar, content. On the bar, Left, Right, Home, End and `1` and `2` switch tab. `/` goes to the filter and `q` quits when the filter does not have focus.

With `--tabs --mouse`:

- click a tab, or the `‹` and `›` marks when the bar is too narrow, to switch tab;
- the wheel over the bar goes to the previous or next tab, and over the content moves the cursor by 3 rows;
- click a row to put the cursor on it (the list does not scroll under the pointer);
- click in the filter to place the cursor in the text.

The status line at the bottom says what the last click did.

## Keys that crash on purpose (list screen)

Press Enter first so the list has focus, then:

| Key | What happens | What it checks |
|---|---|---|
| `c` | An exception in `Update` | the terminal is restored and the exception is rethrown |
| `e` | An exception in a `Cmd.Run` function | the same, from a result coming back to the loop |
| `t` | An unhandled exception on a pool thread | the unhandled-exception hook restores the terminal (the process then aborts) |
| `p` | `Cmd.Print` of a line above the UI | inline mode only: the line stays in the scrollback |

After any of these, and after Ctrl+C, SIGINT or SIGTERM, the shell should be normal: cursor shown, main screen back, no escape sequences echoed when you move or click the mouse. If a terminal is left reporting the mouse, `printf '\e[?1000l\e[?1006l'` turns it off.

## What was checked and what was not

See "Spike findings", "Driver findings", "Picker findings", "TableView findings", "Tabs findings" and "Mouse findings" in `docs/explanation/tui-design.md`.
