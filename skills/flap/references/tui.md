# Flap.Tui reference

`dotnet add package Flap.Tui --prerelease` (beta; depends on `Flap` and `Flap.Console`). Full-screen terminal UIs in the Elm style: a pure model, `update` and `view`. Native AOT and Fable compatible except the real terminal driver (`Tui.run`, `Host`, .NET only). Not built yet: scrolling regions, and the Windows and Linux terminal sides (macOS is the tested driver). Contents: the program · running it · as a Flap command · events and keys · components · layout · overlays · testing.

## The program
```fsharp
open Flap.Tui

type Program<'model,'msg> =
    { Init: Size -> 'model * Cmd<'msg>
      Update: Input<'msg> -> 'model -> 'model * Cmd<'msg>      // Input.Event e | Input.Msg m
      View: Size -> 'model -> Frame                            // Frame = lines + optional cursor
      Subscribe: 'model -> Sub<'msg> list }                    // Sub.Tick TimeSpan
```
`Program.ofEvents init update view` is the shortcut when you have no messages of your own. `Cmd`: `Quit`, `After(delay, msg)`, `Run(fun token -> msg)` (work on the pool; the result comes back as `Input.Msg`), `Print text` (above the UI), `Batch [..]`, `Cmd.none`. `Frame.ofLines lines`, `Frame.withCursor row col`, `Frame.shiftCursor`. `View` returns styled lines, so build them with `Flap.Console` (`Panel`, `Table`, `Region`, `Theme.paint`). Always pass the `Size` you were given; never read the console in `View`.

## Running it
`Tui.run options program` returns `Outcome`: `Quit(model, QuitReason)` (`Requested | CtrlC | Interrupted | Terminated | InputClosed`), `Failed msg`, `Printed`, `UseCustom`. `Tui.options` = alternate screen, Ctrl+C quits, no mouse; change with a record copy: `{ Tui.options with Mouse = MouseMode.Buttons }` (`Mode.AlternateScreen | Inline`, `EscapeTimeoutMs`, `CtrlCQuits = false` to receive Ctrl+C as a key). The terminal is always restored, also on exceptions and signals.

## As a Flap command (the normal way)
`TuiCommand` makes the UI the handler of a subcommand, so `--help`, completions, docs, middleware and hooks work like any command. The program is built from the `Context`, so it can read parsed args and `Context.Look` (colour level, theme, glyphs; follows `--theme`).
```fsharp
let tui =
    Command.create "tui" |> Command.about "Browse in a full-screen UI"
    |> TuiCommand.handlerWith               // what to do with no terminal
        listEntries                         //   fallback: an ordinary handler body (Context -> Result<int,HandlerError>)
        { Tui.options with Mouse = MouseMode.Buttons }
        (fun ctx -> Ui.program ctx.Look)    // Context -> Program<'model,'msg>
        (fun _model -> 0)                   // last model -> exit code
```
No terminal (stdin or stdout piped, `CI`, `TERM=dumb`): `TuiCommand.handler` fails with `error: An interactive terminal is needed` (exit 1); `handlerStatic size` prints the first view once (exit 0); `handlerWith fallback` runs `fallback`, so `mytool tui --json | jq` works. Exit codes: Ctrl+C or SIGINT 130, SIGTERM 143, otherwise `exit model`. Always provide a non-terminal path for tools used in scripts.

## Events and keys
`Event`: `Key of KeyPress`, `Paste of string` (bracketed paste, one event), `Mouse of MouseEvent`, `Resize of Size`, `Tick of TimeSpan`. `KeyPress` = `{ Code; ... modifiers }`; `KeyCode`: `Char s | Enter | Escape | Backspace | Tab | Up | Down | Left | Right | Home | End | PageUp | PageDown | Insert | Delete | F n`. Build with `KeyPress.plain code`, `KeyPress.ofChar "q"`, `KeyPress.withCtrl`. Mouse (alternate screen only, `MouseMode.Buttons`): `MouseEvent` has `Action` (press, release, wheel), `Column`, `Row`; `MouseEvent.isIn box m` hit-tests a `RegionBox`. A lone Escape waits `EscapeTimeoutMs` for the rest of a sequence.

## Components (plain records, no hidden state)
Use these for every text field, single-choice list and multi-choice list rather than writing your own key handling: `TextInput` for text, `Picker` for select, `Picker` with `{ Picker.options label with Multi = true }` for multiselect (Space toggles, Ctrl+A all, Ctrl+D none, `Picker.chosen items state` returns the chosen items), `TableView` for rows, `Tabs` for tabs, `MenuBar` for menus, `DocView` for a long (highlighted) document, `Form` for labelled fields with validation.
Convention: the parent keeps the state in its model; `init`/`empty`, `update options press state : Updated<'s>` (`{ State; Outcome }`), `updateMouse`, `view options look focused width .. state : Frame`. `KeyOutcome`: `Edited | Moved` (consumed), `Ignored` (not its key, the parent handles it), `Submitted` (Enter), `Cancelled` (Escape). The component never decides what Enter or Escape mean. Focus is a field the parent owns: send keys only to the focused component and pass `focused` to `view`. `Focus.next ring current` / `previous` cycles a ring of ids.
- `TextInput` (`TextInputOptions`, `init text`, `text`, `updatePaste`): one-line field with grapheme-aware editing, scrolling, echo modes.
- `Picker` (`Picker.options label`; `update options items query press state`; `current`, `chosen`, `withHeight`): list with cursor, filter query you supply, optional multi-select, paging.
- `TableView` (`TableView.options table (fun row -> cells)`): a `Flap.Console.Table` with a selectable, windowed body; same keys and selection as `Picker`. `TableView.sortable options` adds sorting (`>`/`<` column, `r` reverse, click a header); pass your rows unsorted, the chosen rows follow their rows. `updateMouse options look width height items query mouse state` (as does `Picker.updateMouse`); a click on a `Multi` checkbox toggles it.
- `Tabs` (`Tabs.options label`; `active count state`, `height options`): a tab bar with badges and mouse.
- `MenuBar` (`MenuBar.menu title [ MenuBar.item label value; MenuBar.separator ]`; `update menus press state`, `current menus state` after `Submitted`, `view look width menus state`, `overlay look size row menus state lines` drawn last): F10 or Alt+letter opens; modal while `isOpen`, so route events to it first.
- `DocView` (`DocView.options`; `update options width height lines press state`, `view options look focused width height lines state`, `position`, `percent`, `rowOfLine`, `reveal`): pre-styled lines (e.g. `JsonHighlight.renderThemed` split on `\n`), wrap, scrollbar, wheel. `Wrap = false` scrolls sideways (Left/Right, sideways wheel, Shift+wheel); `LineNumbers`, `TabWidth`. Pass the same lines list each time (rows are cached per list).
- `Form` (`{ Form.options [ FormField.text id label; FormField.checkbox ..; FormField.submit ..; FormField.cancel .. ] with Validate = ... }`; `Form.init`, `update options press state`, `updateMouse options look width mouse state`, `view options look focused width state`, `textOf`, `isChecked`): Tab order inside, messages on Submit, `Submitted`/`Cancelled`. Host a multiselect `Picker` beside it with `Wrap = false`.
- `StatusLine.view look element width left hints`: one line of key hints, e.g. `["q quit"; "? help"]`. Each component has `hints` (`Picker.hints options look`, `Form.hints options look state`, ...); `StatusLine.merge focusedHints programHints` combines them.

## Look (colour level, theme, glyphs)
`view` functions and `StatusLine`/`Overlay` take a `Look` (`Flap.Console`): a record `{ Level: ColourLevel; Theme: Theme; Glyphs: GlyphSet }`. In a `TuiCommand` handler use `ctx.Look`. Elsewhere (a script, a test) build one: `{ Level = NoColour; Theme = Theme.defaultTheme; Glyphs = GlyphSet.Ascii }` (or `GlyphSet.Unicode`). Keep it in the model or close over it in `view`.

## Layout and overlays
`Layout.box region name size` gives the `RegionBox` (Column, Row, Width, Height) of a named `Region` leaf so you can route the mouse and place a cursor; `Layout.heightOf`. Height-aware leaves: `Region.leafIn name size draw` (draw gets width and height), `Region.renderIn region width height`. `Overlay.dialog look title width lines` builds a box; `Overlay.centre size box baseLines` / `Overlay.at size row col box baseLines` paint it over the view (help `?`, confirmations).

## Testing without a terminal
`Scripted.run { ScreenSize = { Width = 80; Height = 24 }; Mode = Mode.AlternateScreen } program cues` runs the real loop on a fake clock and returns `{ Model; Frames; Output; Leave; Cmds; Quit }`. Cues: `Cue.Send input`, `Cue.Advance timespan`. Helpers in `Testing`: `Testing.key "q"`, `typed "text"`, `press KeyCode.Enter`, `click col row`, `wheelDown`, `clickOn "label" frame`, `Testing.text frame` / `lines` (ANSI stripped), `find needle frame`. Assert on frame text or snapshot it. `TuiCommand.run fakeHost ...` tests the command integration.

## Sketch: a counter
```fsharp
let program : Program<int, unit> =
    Program.ofEvents
        (fun _ -> 0, Cmd.none)
        (fun e n ->
            match e with
            | Event.Key k when k = KeyPress.ofChar "q" -> n, Cmd.Quit
            | Event.Key k when k = KeyPress.ofChar "+" -> n + 1, Cmd.none
            | _ -> n, Cmd.none)
        (fun _ n -> Frame.ofLines [ "count: " + string n; "+ to add, q to quit" ])
```
