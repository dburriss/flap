namespace Flap.Console

/// The small set of symbols Flap.Console draws, each with a Unicode and an ASCII form (see `Symbols.glyph`).
[<RequireQualifiedAccess>]
type Symbol =
    /// Something worked: `✔` or `OK`.
    | Success
    /// Something failed: `✘` or `x`.
    | Failure
    /// Be careful: `⚠` or `!`.
    | Warning
    /// Neutral information: `ℹ` or `i`.
    | Info
    /// A suggestion: `💡` or `*`.
    | Tip
    /// A list bullet: `•` or `*`.
    | Bullet
    /// An arrow: `→` or `->`.
    | Arrow
    /// Text was cut: `…` or `...`.
    | Ellipsis
    /// The selected row of a list: `❯` or `>`.
    | Pointer
    /// Between a prompt and its answer: `›` or `>`.
    | Prompt
    /// A hidden character, such as a typed password: `•` or `*`.
    | Mask
    /// A ticked choice: `◉` or `(x)`.
    | Checked
    /// An unticked choice: `◯` or `( )`.
    | Unchecked

/// Symbols with an ASCII fallback, in the style of log-symbols and figures. Pure.
///
/// The status symbols can be styled by a theme (`Symbols.paint`): success, failure, warning, info and tip use
/// the theme element of the same name. Tree guides, table and panel borders and spinner frames have their own
/// ASCII forms (`TreeGuides.ascii`, `Border.toAscii`, `Spinner.line`); `Tree.forGlyphs`, `Table.forGlyphs`
/// and the other `forGlyphs` functions apply them from a `GlyphSet`.
module Symbols =

    /// Every symbol, in the order of the `Symbol` type.
    let all: Symbol list =
        [ Symbol.Success
          Symbol.Failure
          Symbol.Warning
          Symbol.Info
          Symbol.Tip
          Symbol.Bullet
          Symbol.Arrow
          Symbol.Ellipsis
          Symbol.Pointer
          Symbol.Prompt
          Symbol.Mask
          Symbol.Checked
          Symbol.Unchecked ]

    /// The symbol in a glyph set. The ASCII forms use only characters 32 to 126, so they survive any charset.
    let glyph (glyphs: GlyphSet) (symbol: Symbol) : string =
        match glyphs, symbol with
        | GlyphSet.Unicode, Symbol.Success -> "✔"
        | GlyphSet.Ascii, Symbol.Success -> "OK"
        | GlyphSet.Unicode, Symbol.Failure -> "✘"
        | GlyphSet.Ascii, Symbol.Failure -> "x"
        | GlyphSet.Unicode, Symbol.Warning -> "⚠"
        | GlyphSet.Ascii, Symbol.Warning -> "!"
        | GlyphSet.Unicode, Symbol.Info -> "ℹ"
        | GlyphSet.Ascii, Symbol.Info -> "i"
        | GlyphSet.Unicode, Symbol.Tip -> "💡"
        | GlyphSet.Ascii, Symbol.Tip -> "*"
        | GlyphSet.Unicode, Symbol.Bullet -> "•"
        | GlyphSet.Ascii, Symbol.Bullet -> "*"
        | GlyphSet.Unicode, Symbol.Arrow -> "→"
        | GlyphSet.Ascii, Symbol.Arrow -> "->"
        | GlyphSet.Unicode, Symbol.Ellipsis -> "…"
        | GlyphSet.Ascii, Symbol.Ellipsis -> "..."
        | GlyphSet.Unicode, Symbol.Pointer -> "❯"
        | GlyphSet.Ascii, Symbol.Pointer -> ">"
        | GlyphSet.Unicode, Symbol.Prompt -> "›"
        | GlyphSet.Ascii, Symbol.Prompt -> ">"
        | GlyphSet.Unicode, Symbol.Mask -> "•"
        | GlyphSet.Ascii, Symbol.Mask -> "*"
        | GlyphSet.Unicode, Symbol.Checked -> "◉"
        | GlyphSet.Ascii, Symbol.Checked -> "(x)"
        | GlyphSet.Unicode, Symbol.Unchecked -> "◯"
        | GlyphSet.Ascii, Symbol.Unchecked -> "( )"

    /// An emoji for the symbols that have one: `✅`, `❌`, `⚠️`, `ℹ️`, `💡`. Emoji are wider than the text forms
    /// and some terminals draw `⚠️` and `ℹ️` two columns wide although `Width` counts one, so use them in text,
    /// not in aligned columns.
    let emoji (symbol: Symbol) : string option =
        match symbol with
        | Symbol.Success -> Some "✅"
        | Symbol.Failure -> Some "❌"
        | Symbol.Warning -> Some "⚠️"
        | Symbol.Info -> Some "ℹ️"
        | Symbol.Tip -> Some "💡"
        | _ -> None

    /// The emoji when the glyph set is Unicode and the symbol has one, otherwise `glyph`.
    let emojiOr (glyphs: GlyphSet) (symbol: Symbol) : string =
        match glyphs, emoji symbol with
        | GlyphSet.Unicode, Some e -> e
        | _ -> glyph glyphs symbol

    /// The lower-case name used in markup (`[icon=success]`) and by `tryName`.
    let name (symbol: Symbol) : string =
        match symbol with
        | Symbol.Success -> "success"
        | Symbol.Failure -> "failure"
        | Symbol.Warning -> "warning"
        | Symbol.Info -> "info"
        | Symbol.Tip -> "tip"
        | Symbol.Bullet -> "bullet"
        | Symbol.Arrow -> "arrow"
        | Symbol.Ellipsis -> "ellipsis"
        | Symbol.Pointer -> "pointer"
        | Symbol.Prompt -> "prompt"
        | Symbol.Mask -> "mask"
        | Symbol.Checked -> "checked"
        | Symbol.Unchecked -> "unchecked"

    /// Find a symbol by name, ignoring case: `success`, `failure`, `warning`, `info`, `tip`, `bullet`,
    /// `arrow`, `ellipsis`, `pointer`, `prompt`, `mask`, `checked`, `unchecked`.
    let tryName (text: string) : Symbol option =
        let n = text.Trim().ToLowerInvariant()
        all |> List.tryFind (fun s -> name s = n)

    /// The theme element that styles a symbol: the status symbols use the element of the same name, the
    /// pointer uses `Accent`, and the bullet and prompt arrow use `Muted`. The rest are not styled.
    let role (symbol: Symbol) : ThemeElement option =
        match symbol with
        | Symbol.Success -> Some ThemeElement.Success
        | Symbol.Failure -> Some ThemeElement.Failure
        | Symbol.Warning -> Some ThemeElement.Warning
        | Symbol.Info -> Some ThemeElement.Info
        | Symbol.Tip -> Some ThemeElement.Tip
        | Symbol.Pointer -> Some ThemeElement.Accent
        | Symbol.Bullet
        | Symbol.Prompt -> Some ThemeElement.Muted
        | _ -> None

    /// The symbol in the style its theme gives it (see `role`), for a terminal at `level`: the theme is
    /// downgraded to `level` first, so the result is plain at `NoColour`.
    let paint (level: ColourLevel) (theme: Theme) (glyphs: GlyphSet) (symbol: Symbol) : string =
        match role symbol with
        | Some element -> Theme.paint level theme element (glyph glyphs symbol)
        | None -> glyph glyphs symbol
