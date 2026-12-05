# Wrap text to the terminal width

`Width.wrap` and `Width.wrapIndented` word-wrap text to a number of terminal columns. They are pure: they take the width and return the lines, so they work the same under .NET and Fable and are easy to test.

## Wrap a paragraph

```fsharp
open Flap.Console

let term = Terminal.system ()

Width.wrap (term.Width ()) "A long description that should not run past the edge of the terminal."
|> List.iter (printfn "%s")
```

- Lines break at spaces. Spaces at a break are dropped; spaces inside a line are kept.
- `\n` (or `\r\n`) starts a new paragraph, and an empty line stays empty. A paragraph's leading spaces are kept, so indented lists keep their shape on the first line.
- A word longer than the line (a URL, a path) is broken by columns, between grapheme clusters: wide characters such as `日`, emoji sequences such as `👩‍💻`, flags and a letter with its combining marks are never split. See [How display width is measured](../explanation/how-width-is-measured.md).
- Tabs become four spaces.

## Indent, or hang the indent

`wrapIndented initial subsequent width text` puts `initial` before the first line and `subsequent` before every later one. Both count towards `width`.

```fsharp
// A bullet with the continuation lined up under the text
Width.wrapIndented "- " "  " 40 "Restores the cursor if a spinner is interrupted or the process exits."
// - Restores the cursor if a spinner is
//   interrupted or the process exits.

// A description column next to a fixed-width name
let name = "--output <FILE>"
let gap = 24
Width.wrapIndented (Width.pad Left gap ("  " + name)) (String.replicate gap " ") 60 "Where to write the report. Defaults to stdout."
```

## Styled text

Widths ignore ANSI escapes, so styled text wraps where the visible text would. A style that is still open at a break is reset at the end of the line and applied again after the next line's indent, so the indent and any padding you add to the line are never coloured:

```fsharp
Width.wrapIndented "" "    " 30 (Paint.red "a long error message that is styled from start to end")
```

Each returned line can then be padded with `Width.pad` or truncated with `Width.truncate` without leaking a style into the next line.
