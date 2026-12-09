namespace Flap.Tui

open Flap.Console

/// How a tab bar behaves. The tabs are not here: the parent owns them and passes them to `update` and `view`.
type TabsOptions<'a> =
    {
        /// The name of a tab. A parent that wants an icon builds it into the label.
        Label: 'a -> string
        /// A short mark after the label, such as a count. When the bar is too narrow for a whole tab, the label is
        /// cut with an ellipsis and the badge is kept.
        Badge: 'a -> string option
        /// Left and Right (and Tab and Shift+Tab, with `TabKeys`) go from one end to the other. Off by default, as
        /// in `Picker`: the bar stops at the ends. Home and End and the number keys never wrap.
        Wrap: bool
        /// Tab moves to the next tab and Shift+Tab to the previous. Off by default: they are usually the parent's
        /// focus keys, so they are `Ignored` and the parent keeps them.
        TabKeys: bool
        /// The keys 1 to 9 jump to that tab. A number past the last tab is `Ignored`. The parent turns this off
        /// when the keys are needed elsewhere (it sends keys to the bar only while the bar has focus).
        NumberKeys: bool
        /// Draw a rule under the bar, which makes it two lines (see `Tabs.height`).
        Rule: bool
    }

/// The state of a tab bar: the index of the active tab. The bar does not own the content: the parent draws what
/// belongs to the active tab, and it owns the tabs (passed to `update` and `view`), so a count in a badge is
/// always the parent's current one. An index past the last tab is treated as the last tab (see `Tabs.active`).
type Tabs = { Active: int }

/// A row of tabs with one active, drawn in one line (or two with a rule). Pure; compiles under Fable. It follows
/// the component conventions (`Component.fs`).
///
/// Keys it handles:
/// - Left, Right: the previous and next tab (clamped, or wrapping with `Wrap`).
/// - Home, End: the first and last tab.
/// - 1 to 9 (with `NumberKeys`): that tab; `Ignored` when there is no such tab.
/// - Tab, Shift+Tab (with `TabKeys`): next and previous, as Right and Left.
/// `Edited` means the active tab changed, which is when the parent switches its content; `Moved` means the key was
/// used and nothing changed (Right on the last tab, the number of the active tab). Everything else (Enter, Escape,
/// characters, Tab without `TabKeys`, other chords) is `Ignored`. Not covered: closable or reorderable tabs, a tab
/// with its own content, vertical tabs, Ctrl+arrows (terminals disagree), mouse.
[<RequireQualifiedAccess>]
module Tabs =

    /// Clamped at the ends, number keys on, no Tab keys, no rule, no badges.
    let options (label: 'a -> string) : TabsOptions<'a> =
        { Label = label
          Badge = fun _ -> None
          Wrap = false
          TabKeys = false
          NumberKeys = true
          Rule = false }

    /// The first tab active.
    let empty: Tabs = { Active = 0 }

    /// The state with this tab active (a negative index is the first tab).
    let select (index: int) (_state: Tabs) : Tabs = { Active = max 0 index }

    /// The active tab as an index into `count` tabs: the stored index limited to the tabs that exist, 0 when there
    /// are none. Use it to pick what to draw when the tabs may have changed since the last key.
    let active (count: int) (state: Tabs) : int =
        if count <= 0 then 0 else Viewport.clamp 0 (count - 1) state.Active

    /// The lines of the bar: 2 with a `Rule`, else 1. Use it for the height of the `Region` leaf.
    let height (options: TabsOptions<'a>) : int = if options.Rule then 2 else 1

    // ---- update ---------------------------------------------------------------------------------------------

    /// Give the bar a key. The parent sends keys only to the bar when it has focus.
    let update (options: TabsOptions<'a>) (items: 'a list) (press: KeyPress) (state: Tabs) : Updated<Tabs> =
        let count = List.length items
        let current = active count state

        let result (outcome: KeyOutcome) (next: int) : Updated<Tabs> =
            { State = { Active = next }; Outcome = outcome }

        let go (target: int) =
            result (if target = current then KeyOutcome.Moved else KeyOutcome.Edited) target

        let step (delta: int) =
            if count = 0 then
                result KeyOutcome.Moved 0
            elif options.Wrap then
                go (((current + delta) % count + count) % count)
            else
                go (Viewport.clamp 0 (count - 1) (current + delta))

        let jump (target: int) =
            if count = 0 then result KeyOutcome.Moved 0 else go target

        match press.Code, press.Ctrl, press.Alt, press.Shift with
        | KeyCode.Left, false, false, false -> step -1
        | KeyCode.Right, false, false, false -> step 1
        | KeyCode.Home, false, false, false -> jump 0
        | KeyCode.End, false, false, false -> jump (count - 1)
        | KeyCode.Tab, false, false, false when options.TabKeys -> step 1
        | KeyCode.Tab, false, false, true when options.TabKeys -> step -1
        | KeyCode.Char c, false, false, false when options.NumberKeys && c.Length = 1 && c.[0] >= '1' && c.[0] <= '9' ->
            let target = int c.[0] - int '0' - 1
            if target < count then go target else result KeyOutcome.Ignored current
        | _ -> result KeyOutcome.Ignored current

    // ---- view -----------------------------------------------------------------------------------------------

    let private styled (look: Look) (element: ThemeElement) (text: string) : string =
        if text = "" then
            text
        else
            Style.renderAt look.Level (Theme.styleOf element look.Theme) text

    // The label and badge as one text, in `room` columns: the label gives way first, so the badge stays.
    let private fitText (ellipsis: string) (room: int) (label: string) (badge: string) : string =
        let whole = if badge = "" then label else label + " " + badge

        if Width.display whole <= room then whole
        elif badge <> "" && room >= Width.display badge + 2 then
            Width.truncateWith ellipsis (room - Width.display badge - 1) label + " " + badge
        else
            Width.truncateWith ellipsis room whole

    /// The bar drawn in `width` columns: one line, then the rule when `Rule`. The active tab is `[Label]` (in the
    /// accent colour when `focused`, plain when not) and the others are ` Label ` in the muted colour, so the
    /// active tab shows without colour too and activating a tab does not move its neighbours. When the tabs do
    /// not fit, the window of whole tabs is centred on the active one, with `‹` before and `›` after when tabs are
    /// hidden on that side (`<` and `>` in ASCII). When even the active tab alone does not fit, the marks go, then
    /// the brackets (under 3 columns), and its label is cut with an ellipsis without splitting a wide character.
    /// With no tabs the bar is empty. The frame never has a terminal cursor. A width under 1 gives no lines.
    let view
        (options: TabsOptions<'a>)
        (look: Look)
        (focused: bool)
        (width: int)
        (items: 'a list)
        (state: Tabs)
        : Frame =
        if width < 1 then
            Frame.ofLines []
        else
            let n = List.length items
            let a = active n state
            let ellipsis = Symbols.glyph look.Glyphs Symbol.Ellipsis
            let leftMark, rightMark = if look.Glyphs = GlyphSet.Ascii then "<", ">" else "‹", "›"
            let markWidth = max (Width.display leftMark) (Width.display rightMark)
            let labels = items |> List.map (fun item -> options.Label item, defaultArg (options.Badge item) "") |> Array.ofList
            let cellText (label: string, badge: string) = if badge = "" then label else label + " " + badge
            let widths = labels |> Array.map (fun l -> Width.display (cellText l) + 2)

            let cell (i: int) : string =
                let text = cellText labels.[i]

                if i = a then
                    let box = "[" + text + "]"
                    if focused then styled look ThemeElement.Accent box else box
                else
                    styled look ThemeElement.Muted (" " + text + " ")

            let bar =
                if n = 0 then
                    ""
                else
                    // the window [s, e] of whole tabs around the active one: grow right, then left, while it fits
                    let mutable s = a
                    let mutable e = a
                    let mutable used = widths.[a]

                    let marks (s: int) (e: int) =
                        (if s > 0 then markWidth else 0) + (if e < n - 1 then markWidth else 0)

                    if Array.sum widths <= width then
                        s <- 0
                        e <- n - 1
                    else
                        let mutable grew = true

                        while grew do
                            grew <- false

                            if e < n - 1 && used + widths.[e + 1] + marks s (e + 1) <= width then
                                e <- e + 1
                                used <- used + widths.[e]
                                grew <- true

                            if s > 0 && used + widths.[s - 1] + marks (s - 1) e <= width then
                                s <- s - 1
                                used <- used + widths.[s]
                                grew <- true

                    if s = e && widths.[a] + marks s e > width then
                        // the active tab alone, without marks, then without brackets, then cut
                        if widths.[a] <= width then
                            cell a
                        else
                            let label, badge = labels.[a]

                            if width >= 3 then
                                let box = "[" + fitText ellipsis (width - 2) label badge + "]"
                                if focused then styled look ThemeElement.Accent box else box
                            else
                                let text = Width.truncateWith ellipsis width (cellText labels.[a])
                                if focused then styled look ThemeElement.Accent text else text
                    else
                        (if s > 0 then styled look ThemeElement.Muted leftMark else "")
                        + String.concat "" [ for i in s..e -> cell i ]
                        + (if e < n - 1 then styled look ThemeElement.Muted rightMark else "")

            if options.Rule then
                let line = if look.Glyphs = GlyphSet.Ascii then "-" else "─"
                Frame.ofLines [ bar; styled look ThemeElement.Muted (String.replicate width line) ]
            else
                Frame.ofLines [ bar ]
