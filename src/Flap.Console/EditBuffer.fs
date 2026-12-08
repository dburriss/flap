namespace Flap.Console

/// A single line of text being edited, with a cursor. `Cursor` is a grapheme index, `0` (before the first
/// grapheme) to the number of graphemes (after the last), so it is never inside an emoji sequence or a letter
/// with its combining marks, and it does not depend on UTF-16 length or on how wide the terminal draws things.
/// The functions in `EditBuffer` clamp a cursor that is out of range, so a hand-built value is safe to pass.
type EditBuffer = { Text: string; Cursor: int }

/// The pure parts of editing one line: insert, delete, move by character or word, kill to either end, and
/// the columns needed to draw it in a field narrower than the text. Nothing here reads keys or draws, so a
/// text input can map keys to these functions. Not covered: several lines, undo, selection. Compiles under
/// Fable.
module EditBuffer =

    let private graphemeArray (text: string) : string[] = Width.graphemes text |> Array.ofList

    let private join (parts: string[]) (start: int) (stop: int) : string =
        if stop <= start then "" else System.String.Concat(parts.[start .. stop - 1])

    let private cursorIn (count: int) (b: EditBuffer) : int = Viewport.clamp 0 count b.Cursor

    // Text as a buffer wants it: escape sequences and control characters out, line breaks and tabs as spaces.
    let private sanitise (s: string) : string =
        let plain = Width.stripAnsi s
        let sb = System.Text.StringBuilder()
        let mutable i = 0

        while i < plain.Length do
            let c = plain.[i]

            if c = '\r' then
                sb.Append ' ' |> ignore

                if i + 1 < plain.Length && plain.[i + 1] = '\n' then
                    i <- i + 1
            elif c = '\n' || c = '\t' then
                sb.Append ' ' |> ignore
            elif not (System.Char.IsControl c) then
                sb.Append c |> ignore

            i <- i + 1

        sb.ToString()

    // Rebuild from graphemes, putting the cursor after `before` more graphemes of text than before the edit.
    let private make (gs: string[]) (cursor: int) : EditBuffer =
        { Text = join gs 0 gs.Length
          Cursor = Viewport.clamp 0 gs.Length cursor }

    /// An empty buffer.
    let empty: EditBuffer = { Text = ""; Cursor = 0 }

    /// A buffer holding `text` with the cursor at the end. The text is cleaned as `insert` does.
    let ofText (text: string) : EditBuffer =
        let clean = sanitise text
        { Text = clean; Cursor = (graphemeArray clean).Length }

    /// The number of graphemes in the text.
    let length (b: EditBuffer) : int = (graphemeArray b.Text).Length

    /// The buffer with its cursor limited to `0` .. `length`.
    let clamp (b: EditBuffer) : EditBuffer =
        { b with Cursor = Viewport.clamp 0 (length b) b.Cursor }

    /// An empty buffer (the same as `empty`).
    let clear (_: EditBuffer) : EditBuffer = empty

    /// Insert text at the cursor and move the cursor after it. Works for a typed character and a pasted
    /// string alike. Line breaks (`\r\n`, `\r`, `\n`) and tabs become one space each; escape sequences and
    /// every other control character are dropped, so the text can be drawn as it is. Inserting nothing (or
    /// only dropped characters) changes nothing but a clamped cursor.
    let insert (s: string) (b: EditBuffer) : EditBuffer =
        let clean = sanitise s
        let gs = graphemeArray b.Text
        let c = cursorIn gs.Length b

        if clean = "" then
            { b with Cursor = c }
        else
            let before = join gs 0 c
            let after = join gs c gs.Length
            let whole = graphemeArray (before + clean + after)
            // A combining mark typed after a letter joins it, so count the graphemes of what precedes the cursor.
            let cursor = (graphemeArray (before + clean)).Length
            make whole cursor

    /// Delete the grapheme before the cursor (Backspace). Nothing at the start.
    let backspace (b: EditBuffer) : EditBuffer =
        let gs = graphemeArray b.Text
        let c = cursorIn gs.Length b

        if c = 0 then
            { b with Cursor = c }
        else
            make (Array.append gs.[.. c - 2] gs.[c ..]) (c - 1)

    /// Delete the grapheme at the cursor (Delete). Nothing at the end.
    let delete (b: EditBuffer) : EditBuffer =
        let gs = graphemeArray b.Text
        let c = cursorIn gs.Length b

        if c >= gs.Length then
            { b with Cursor = c }
        else
            make (Array.append gs.[.. c - 1] gs.[c + 1 ..]) c

    /// Move the cursor one grapheme left. Stays at the start.
    let left (b: EditBuffer) : EditBuffer =
        { b with Cursor = Viewport.clamp 0 (length b) (b.Cursor - 1) }

    /// Move the cursor one grapheme right. Stays at the end.
    let right (b: EditBuffer) : EditBuffer =
        { b with Cursor = Viewport.clamp 0 (length b) (b.Cursor + 1) }

    /// Move the cursor to the start of the text.
    let toStart (b: EditBuffer) : EditBuffer = { b with Cursor = 0 }

    /// Move the cursor to the end of the text.
    let toEnd (b: EditBuffer) : EditBuffer = { b with Cursor = length b }

    // A word is a run of letters and digits; everything else (space, punctuation, symbols, emoji) separates.
    let private isWord (g: string) : bool = g <> "" && System.Char.IsLetterOrDigit(g, 0)

    let private wordLeftFrom (gs: string[]) (c: int) : int =
        let mutable i = c

        while i > 0 && not (isWord gs.[i - 1]) do
            i <- i - 1

        while i > 0 && isWord gs.[i - 1] do
            i <- i - 1

        i

    let private wordRightFrom (gs: string[]) (c: int) : int =
        let mutable i = c

        while i < gs.Length && not (isWord gs.[i]) do
            i <- i + 1

        while i < gs.Length && isWord gs.[i] do
            i <- i + 1

        i

    /// Move to the start of the word before the cursor: over separators, then over the word. A word is a run
    /// of letters and digits; spaces, punctuation and symbols separate words, however many in a row.
    let wordLeft (b: EditBuffer) : EditBuffer =
        let gs = graphemeArray b.Text
        { b with Cursor = wordLeftFrom gs (cursorIn gs.Length b) }

    /// Move to the end of the word after the cursor: over separators, then over the word.
    let wordRight (b: EditBuffer) : EditBuffer =
        let gs = graphemeArray b.Text
        { b with Cursor = wordRightFrom gs (cursorIn gs.Length b) }

    // Remove the graphemes from `lo` up to `hi` and put the cursor at `lo`.
    let private cut (gs: string[]) (lo: int) (hi: int) : EditBuffer =
        make (Array.append gs.[.. lo - 1] gs.[hi ..]) lo

    /// Delete from the start of the word before the cursor up to the cursor (Alt+Backspace).
    let deleteWordLeft (b: EditBuffer) : EditBuffer =
        let gs = graphemeArray b.Text
        let c = cursorIn gs.Length b
        cut gs (wordLeftFrom gs c) c

    /// Delete from the cursor to the end of the word after it (Alt+D).
    let deleteWordRight (b: EditBuffer) : EditBuffer =
        let gs = graphemeArray b.Text
        let c = cursorIn gs.Length b
        cut gs c (wordRightFrom gs c)

    /// Delete everything from the cursor to the end of the text (Ctrl+K).
    let killToEnd (b: EditBuffer) : EditBuffer =
        let gs = graphemeArray b.Text
        let c = cursorIn gs.Length b
        cut gs c gs.Length

    /// Delete everything from the start of the text to the cursor (Ctrl+U); the cursor goes to the start.
    let killToStart (b: EditBuffer) : EditBuffer =
        let gs = graphemeArray b.Text
        let c = cursorIn gs.Length b
        cut gs 0 c

    /// The display column of the cursor, counting from the start of the text: the width of what is before
    /// it, with a wide character as two columns.
    let cursorColumn (b: EditBuffer) : int =
        let gs = graphemeArray b.Text
        let c = cursorIn gs.Length b
        Width.display (join gs 0 c)

    /// The part of the text to draw in a field `room` columns wide, scrolled so the cursor is in view, and the
    /// cursor's column inside that part. `start` is the grapheme the previous window began with (use 0 the
    /// first time); the window moves only as far as it must, so it does not jump while the cursor moves
    /// inside it. Returns the new start to keep in the model. The cursor needs a column of its own: at the
    /// end of the text it takes one past the last character, on a character it takes that character's
    /// width. A wide character is never cut in half; a field too narrow for the character under the cursor
    /// shows nothing. A `room` of 0 or less gives `(0, "", 0)`.
    let windowFrom (start: int) (room: int) (b: EditBuffer) : int * string * int =
        if room <= 0 then
            0, "", 0
        else
            let gs = graphemeArray b.Text
            let c = cursorIn gs.Length b
            let widths = gs |> Array.map Width.display
            let cell = if c < gs.Length then widths.[c] else 1
            let mutable s = Viewport.clamp 0 c start
            // Columns from `s` up to the cursor.
            let mutable used = 0

            for i in s .. c - 1 do
                used <- used + widths.[i]

            while s < c && used + cell > room do
                used <- used - widths.[s]
                s <- s + 1

            s, Width.takeColumns room (join gs s gs.Length), used

    /// The part of the text to draw in a field `room` columns wide with the cursor in view, and the cursor's
    /// column inside it: `windowFrom 0` without the start. The window begins at the start of the text and
    /// scrolls only when the cursor would not fit, so a cursor in the middle of a long line sits at the right
    /// edge. Keep the start (`windowFrom`) for a steadier view.
    let window (room: int) (b: EditBuffer) : string * int =
        let _, text, col = windowFrom 0 room b
        text, col
