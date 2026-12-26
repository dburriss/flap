# Add a menu bar, a sortable table, a document viewer and a form to a full-screen UI

`Flap.Tui` components are plain records the parent keeps in its model: it calls their `update` (keys), `updateMouse` and `view`, and decides what `Submitted` and `Cancelled` mean. This page shows the four bigger widgets and how a status line follows the focus. Why they are shaped this way is in [Full-screen terminal UIs](../explanation/tui-design.md).

The snippets share these:

```fsharp
open Flap.Console
open Flap.Tui

let look = Ask.defaultLook ColourLevel.TrueColour   // in a command: the Look from the context
```

## Add a menu bar

The menus are yours, and an item carries any value you like:

```fsharp
type Action = OpenFile | Quit | About

let menus =
    [ MenuBar.menu "File" [ MenuBar.itemWithHint "Open" "Ctrl+O" OpenFile; MenuBar.separator; MenuBar.itemWithHint "Quit" "q" Quit ]
      MenuBar.menu "Help" [ MenuBar.item "About" About ] ]
```

Keep a `MenuBar` in the model (`MenuBar.empty`). While a menu is open it is modal, so give it events first; while it is closed give it the keys too, because F10 and Alt with a title's first letter open it and everything else comes back `Ignored`:

```fsharp
let onKey (k: KeyPress) (m: Model) =
    let u = MenuBar.update menus k m.Bar
    match u.Outcome with
    | KeyOutcome.Submitted -> run (MenuBar.current menus u.State) { m with Bar = u.State }
    | KeyOutcome.Ignored when not (MenuBar.isOpen m.Bar) -> onOtherKey k m
    | _ -> { m with Bar = u.State }, Cmd.none
```

Draw the bar as the top line and the dropdown last, over everything else:

```fsharp
let lines = (MenuBar.view look size.Width menus m.Bar).Lines @ body
Frame.ofLines (MenuBar.overlay look size 0 menus m.Bar lines)
```

For the mouse, pass the event relative to the bar's top-left cell (row 0 is the bar, the rows under it are the dropdown) and the bar's width: `MenuBar.updateMouse look size.Width menus mouse m.Bar`. A click on an item is `Submitted`, like Enter; while a menu is open every other event is `Moved`, so nothing under the dropdown reacts to it.

## Let the user sort a table

Turn sorting on with `TableView.sortable`; the rows are compared by their cells' text, numbers as numbers:

```fsharp
let table = TableView.sortable (TableView.options (TableView.compact definition) cells)
```

`>` and `<` sort by the next and previous column, `r` reverses, and a click on a header sorts by that column (a second click reverses it). `updateMouse` needs the look and size the table is drawn with:

```fsharp
TableView.updateMouse table look box.Width box.Height rows query local m.Table
```

Pass the rows in your own order and leave them there. The table sorts what it shows, and the chosen rows (`TableView.chosen`) and the cursor stay on their rows through any sort. For an order of your own, set `Compare = Some (fun column a b -> ...)`. To start sorted, use `TableView.sortBy table rows query (Some { Column = 0; Descending = false }) TableView.empty`.

## Show a long document

`DocView` scrolls lines that are already styled, so any highlighter can feed it:

```fsharp
let lines = (JsonHighlight.renderThemed look.Theme look.Level json).Split('\n') |> List.ofArray
```

It wraps long lines and draws a scrollbar by default (`DocView.options`). Scrolling depends on how many rows the lines wrap to, so `update` and `updateMouse` take the width and height of the box, as `view` does:

```fsharp
let u = DocView.update DocView.options box.Width box.Height lines k m.Doc
let frame = DocView.view DocView.options look focused box.Width box.Height lines m.Doc
let where = DocView.position DocView.options box.Width box.Height lines m.Doc   // First, Shown, Total
```

`DocView.percent where` gives 0 to 100 for a status line. The wheel scrolls, and a click on the scrollbar jumps there.

Keep the lines in your model and pass that same list every time: the view works out the rows once per list and width, so a long document is not wrapped again on every key. To change a few lines, map the list and keep the other strings as they are (`List.mapi (fun i l -> if i = changed then edit l else l)`): only the changed lines are wrapped again.

For logs, tables and code, where wrapping gets in the way, turn it off and number the lines. Left and Right (and the sideways wheel, or Shift with the wheel) then scroll sideways, and the numbers stay put:

```fsharp
let options = { DocView.options with Wrap = false; LineNumbers = true }
let where = DocView.position options box.Width box.Height lines m.Doc   // also Column and Widest
```

To bring a search match into view, give `DocView.reveal` its line and column: it scrolls only when the match is not already shown.

## Build a form

```fsharp
let signup =
    { Form.options
        [ FormField.text "name" "Name"
          FormField.textWith { TextInput.options with Echo = EchoMode.Masked '•' } "secret" "Password"
          FormField.checkbox "terms" "Accept terms"
          FormField.submit "save" "Save"
          FormField.cancel "cancel" "Cancel" ] with
        Validate = fun f -> [ if Form.textOf "name" f = "" then "name", "a name is needed" ] }
```

Keep `Form.init signup` in the model and send it keys while it has the focus. Tab and Shift+Tab move between its fields. When the user presses Save, the form validates: it shows the messages under their fields and reports `Edited`, or it reports `Submitted` when there are none. Read the values with `Form.textOf` and `Form.isChecked`. Escape and Cancel report `Cancelled`. For the mouse, `Form.updateMouse signup look width local m.Form` focuses a field, toggles a box or presses a button.

A multiselect list is a `Picker` you host beside the form. Set `Wrap = false` on the form options: Tab past its last field then comes back `Ignored`, and you move the focus to the picker. When the focus comes back, call `Form.focusOn "name"`.

## Show the keys for what has the focus

Each component has a `hints` function (`Picker.hints`, `TableView.hints`, `DocView.hints`, `Form.hints`, `MenuBar.hints`, `Tabs.hints`, `TextInput.hints`). `StatusLine.merge` puts the focused component's hints before the program's own, and leaves out a program hint for a key the component already names:

```fsharp
let focusedHints =
    if MenuBar.isOpen m.Bar then MenuBar.hints look m.Bar
    else
        match m.Focus with
        | OnTable -> TableView.hints table look
        | OnForm -> Form.hints signup look m.Form
        | OnDoc -> DocView.hints DocView.options look

StatusLine.view look ThemeElement.Info size.Width "ready" (StatusLine.merge focusedHints [ "q quit"; "? help" ])
```

When the line is too narrow, `StatusLine.view` drops hints from the end, so the program's go first.
