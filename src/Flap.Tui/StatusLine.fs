namespace Flap.Tui

open Flap.Console

/// A one-line band for a header or a status line: text on the left, key hints on the right, drawn in the theme.
/// Pure; compiles under Fable.
[<RequireQualifiedAccess>]
module StatusLine =

    // One column of margin at each end, and at least two columns between the text and the hints.
    let private margin = 1
    let private gap = 2

    /// The line for `width` columns, as one string with no newline. It is the theme's style for `element`, made
    /// inverse so it reads as a band (`Header` for a title, `Info` for a status line suit most themes), and always
    /// exactly `width` columns wide (measured with `Width`, so wide characters count as two).
    ///
    /// `left` is the text at the start. `hints` are the key hints at the end, most important first, joined by two
    /// spaces: when they do not all fit beside `left`, the last ones are dropped, never cut in half. When even
    /// `left` does not fit it is shortened with the glyph set's ellipsis, and no hints are shown. A width below 1
    /// gives an empty line.
    let view (look: Look) (element: ThemeElement) (width: int) (left: string) (hints: string list) : string =
        if width < 1 then
            ""
        else
            let room = width - 2 * margin
            let leftWidth = Width.display left

            let fits (shown: string list) =
                leftWidth + gap + Width.display (String.concat "  " shown) <= room

            let rec keep (shown: string list) =
                match shown with
                | [] -> []
                | _ when fits shown -> shown
                | _ -> keep (List.take (List.length shown - 1) shown)

            let shown = keep (hints |> List.filter (fun h -> h <> ""))
            let ellipsis = Symbols.glyph look.Glyphs Symbol.Ellipsis

            let body =
                if shown.IsEmpty then
                    Width.truncateWith ellipsis (max 0 room) left
                else
                    let right = String.concat "  " shown
                    let between = room - leftWidth - Width.display right
                    left + String.replicate between " " + right

            let line = Width.pad Align.Left width (String.replicate margin " " + body)
            let style = Style.inverse (Theme.styleOf element look.Theme)
            Style.renderAt look.Level style line
