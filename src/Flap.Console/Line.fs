namespace Flap.Console

/// What a count measures: plain items, or bytes (shown as `12.3 MiB`).
type ProgressUnit =
    | Items
    | Bytes

/// A snapshot of one task, everything a line needs. Time is passed in (`ElapsedMs`), so rendering is pure and
/// tests are deterministic.
type TaskView =
    {
        Message: string
        Pos: int64
        /// The total, when known. `None` for an open-ended task.
        Len: int64 option
        Unit: ProgressUnit
        ElapsedMs: int64
        Finished: bool
        /// A step counter that drives spinner frames.
        Tick: int
    }

/// One part of a progress line (see `Line`).
type LineColumn =
    /// Literal text.
    | Text of string
    /// The task's message.
    | Message
    /// A spinner frame.
    | Spin of Spinner
    /// A symbol (see `Symbols`): `✔` for `Success`, or `OK` with `Line.renderFor GlyphSet.Ascii`. A template writes
    /// it as `[icon=success]`.
    | Icon of Symbol
    /// `42%`, or `-%` when the length is unknown.
    | Percent
    /// The position: `42`, or `12.3 MiB` for bytes.
    | Position
    /// The length: `100`, `118 MiB`, or `?` when unknown.
    | Length
    /// `42/100`.
    | PosLen
    /// A bar. Without a width it takes whatever space is left. While the length is unknown it pulses
    /// (`Progress.pulse`, one step per `Tick`) instead of filling.
    | Bar of BarStyle * int option
    /// The classic bar line (`label [███░░]  42%`), exactly what `Progress.render` draws; takes the rest of the line.
    | Classic of ProgressBar
    /// Time left, `0:42`, or `--:--` while unknown.
    | Eta
    /// Time since the start.
    | Elapsed
    /// Average items or bytes per second, `-/s` while unknown.
    | Rate
    /// Draw the column in a style.
    | Styled of Style * LineColumn
    /// Show the column's count in this unit instead of the task's (`Position`, `Length`, `PosLen`, `Rate`).
    | As of ProgressUnit * LineColumn
    /// Pad or truncate the column to exactly this many columns.
    | Fixed of int * LineColumn

/// Why a template could not be read.
type TemplateError =
    | UnknownField of name: string * position: int
    | BadArgument of field: string * argument: string * position: int
    | UnclosedField of position: int
    | StrayBrace of position: int
    | BadMarkup of string

/// Composing and rendering progress lines. Pure.
module Line =

    /// The default line for a task with a known length: `Progress.render`'s output.
    let classic: LineColumn list = [ Classic Progress.bar ]

    /// The default line for an open-ended task: `⠹ message`.
    let spinner: LineColumn list = [ Spin Spinner.dots; Text " "; Message ]

    /// The default for a task: `classic` when its length is known, otherwise `spinner`.
    let defaultFor (len: int64 option) : LineColumn list =
        match len with
        | Some _ -> classic
        | None -> spinner

    // ---- evaluating columns ----

    type private Piece =
        | Lit of Style list * string
        | Msg of Style list * string
        | Flex of Style list * (int -> string)

    let private fraction (v: TaskView) : float =
        match v.Len with
        | Some l when l > 0L -> Progress.clamp (float v.Pos / float l)
        | _ -> 0.0

    let private count (u: ProgressUnit) (n: int64) : string =
        match u with
        | Bytes -> Format.bytes n
        | Items -> Format.items n

    let private barLine (s: BarStyle) (p: float) (w: int) : string =
        Progress.render
            { Label = None
              ShowPercent = false
              Style = s }
            p
            (max 1 w)

    // A bar for a known length; a pulsing one while the length is unknown.
    let private barOf (s: BarStyle) (v: TaskView) (w: int) : string =
        match v.Len with
        | None -> Progress.pulse s v.Tick (max 1 w)
        | Some _ -> barLine s (fraction v) w

    let rec private text (g: GlyphSet) (u: ProgressUnit) (v: TaskView) (c: LineColumn) : string option =
        match c with
        | Text t -> Some t
        | Message -> Some v.Message
        | Spin s -> Some(Spinner.frameAt s v.Tick)
        | Icon sym -> Some(Symbols.glyph g sym)
        | Percent ->
            match v.Len with
            | Some l when l > 0L -> Some((string (Progress.percent (fraction v))).PadLeft 3 + "%")
            | _ -> Some "  -%"
        | Position -> Some(count u v.Pos)
        | Length ->
            match v.Len with
            | Some l -> Some(count u l)
            | None -> Some "?"
        | PosLen ->
            let l =
                match v.Len with
                | Some l -> count u l
                | None -> "?"

            Some(count u v.Pos + "/" + l)
        | Eta ->
            match v.Len with
            | Some l ->
                match Format.eta v.Pos l v.ElapsedMs with
                | Some ms -> Some(Format.duration ms)
                | None -> Some "--:--"
            | None -> Some "--:--"
        | Elapsed -> Some(Format.duration v.ElapsedMs)
        | Rate -> Some(Format.perSecond (u = Bytes) (Format.rate v.Pos v.ElapsedMs))
        | Bar _
        | Classic _ -> None
        | Styled(_, inner) -> text g u v inner
        | As(u2, inner) -> text g u2 v inner
        | Fixed(_, inner) -> text g u v inner

    let rec private eval (g: GlyphSet) (styles: Style list) (u: ProgressUnit) (v: TaskView) (c: LineColumn) : Piece list =
        match c with
        | Styled(s, inner) -> eval g (styles @ [ s ]) u v inner
        | As(u2, inner) -> eval g styles u2 v inner
        | Bar(s, Some w) -> [ Lit(styles, barOf s v w) ]
        | Bar(s, None) -> [ Flex(styles, barOf s v) ]
        | Classic b ->
            let b =
                if v.Message = "" then b else { b with Label = Some v.Message }

            [ Flex(styles, fun w -> Progress.renderWith (Symbols.glyph g Symbol.Ellipsis) b (fraction v) (max 1 w)) ]
        | Fixed(n, Bar(s, _)) -> [ Lit(styles, barOf s v n) ]
        | Fixed(n, inner) ->
            let t = defaultArg (text g u v inner) ""
            let align = (match inner with Message | Text _ -> Left | _ -> Right)
            [ Lit(styles, Width.pad align n (Width.truncateWith (Symbols.glyph g Symbol.Ellipsis) n t)) ]
        | Message -> [ Msg(styles, v.Message) ]
        | other -> [ Lit(styles, defaultArg (text g u v other) "") ]

    let private paint (level: ColourLevel) (styles: Style list) (s: string) : string =
        if s = "" then s else styles |> List.fold (fun acc st -> Style.renderAt level st acc) s

    // A bar never gets squeezed below this by a long message.
    let private minFlex = 10

    // The columns laid out in `width`, drawn with the glyph set `g` (an ellipsis for a shortened message, the
    // glyphs of icons).
    let private renderCore (g: GlyphSet) (level: ColourLevel) (columns: LineColumn list) (view: TaskView) (width: int) : string =
        let ell = Symbols.glyph g Symbol.Ellipsis
        let pieces = columns |> List.collect (eval g [] view.Unit view)

        let fixedW =
            pieces
            |> List.sumBy (function
                | Lit(_, s) -> Width.display s
                | _ -> 0)

        let flexN =
            pieces
            |> List.sumBy (function
                | Flex _ -> 1
                | _ -> 0)

        let avail = max 0 (width - fixedW)
        let mutable msgBudget = max 0 (avail - flexN * minFlex)
        let mutable left = avail
        // Messages first (in order), within their budget.
        let shortened =
            pieces
            |> List.map (function
                | Msg(st, m) ->
                    let t = Width.truncateWith ell msgBudget m
                    msgBudget <- msgBudget - Width.display t
                    left <- left - Width.display t
                    Lit(st, t)
                | p -> p)

        let mutable remaining = flexN

        let parts =
            shortened
            |> List.map (function
                | Lit(st, s) -> paint level st s
                | Flex(st, f) ->
                    let w = left / remaining
                    left <- left - w
                    remaining <- remaining - 1
                    paint level st (f w)
                | Msg(st, s) -> paint level st s)

        let line = String.concat "" parts
        if Width.display line > width then Width.truncateWith ell width line else line

    /// Render `columns` for `view` in at most `width` columns. Fixed parts are laid out first; a long message
    /// is shortened (with `…`) before the bar loses its space, and the bar takes whatever is left. Colours are
    /// downgraded to `level`, and are plain at `NoColour`.
    let render (level: ColourLevel) (columns: LineColumn list) (view: TaskView) (width: int) : string =
        renderCore GlyphSet.Unicode level columns view width

    /// The columns for a glyph set: with ASCII, spinners that are not ASCII become `Spinner.line` and bars
    /// with other glyphs become `Progress.ascii` (see `Spinner.forGlyphs`, `Progress.styleFor`). Text you wrote
    /// yourself (`Text`) is left alone. With Unicode the columns are unchanged.
    let forGlyphs (glyphs: GlyphSet) (columns: LineColumn list) : LineColumn list =
        let rec col (c: LineColumn) : LineColumn =
            match c with
            | Spin s -> Spin(Spinner.forGlyphs glyphs s)
            | Bar(s, w) -> Bar(Progress.styleFor glyphs s, w)
            | Classic b -> Classic { b with Style = Progress.styleFor glyphs b.Style }
            | Styled(st, inner) -> Styled(st, col inner)
            | As(u, inner) -> As(u, col inner)
            | Fixed(n, inner) -> Fixed(n, col inner)
            | other -> other

        match glyphs with
        | GlyphSet.Unicode -> columns
        | GlyphSet.Ascii -> columns |> List.map col

    /// Like `render` for a glyph set: the columns as `forGlyphs` gives them and `...` for a shortened message.
    /// With `GlyphSet.Unicode` it is `render`.
    let renderFor (glyphs: GlyphSet) (level: ColourLevel) (columns: LineColumn list) (view: TaskView) (width: int) : string =
        renderCore glyphs level (forGlyphs glyphs columns) view width

    // ---- templates ----

    type private Tok =
        | TLit of string
        | TField of string * string list * int

    let private tokenise (t: string) : Result<Tok list, TemplateError> =
        let toks = ResizeArray<Tok>()
        let sb = System.Text.StringBuilder()
        let mutable err = None
        let mutable i = 0

        let flush () =
            if sb.Length > 0 then
                toks.Add(TLit(sb.ToString()))
                sb.Clear() |> ignore

        while err.IsNone && i < t.Length do
            let c = t.[i]

            if c = '{' then
                if i + 1 < t.Length && t.[i + 1] = '{' then
                    sb.Append '{' |> ignore
                    i <- i + 2
                else
                    let close = t.IndexOf('}', i + 1)

                    if close < 0 then
                        err <- Some(UnclosedField i)
                    else
                        flush ()
                        let body = t.Substring(i + 1, close - i - 1)
                        let name, args =
                            match body.IndexOf ':' with
                            | -1 -> body.Trim(), []
                            | k ->
                                body.Substring(0, k).Trim(),
                                body.Substring(k + 1).Split(',') |> Array.map (fun a -> a.Trim()) |> List.ofArray

                        toks.Add(TField(name, args, i))
                        i <- close + 1
            elif c = '}' then
                if i + 1 < t.Length && t.[i + 1] = '}' then
                    sb.Append '}' |> ignore
                    i <- i + 2
                else
                    err <- Some(StrayBrace i)
            else
                sb.Append c |> ignore
                i <- i + 1

        match err with
        | Some e -> Error e
        | None ->
            flush ()
            Ok(List.ofSeq toks)

    let private tryInt (s: string) : int option =
        if s <> "" && s |> Seq.forall System.Char.IsDigit && s.Length < 6 then Some(int s) else None

    let private field (name: string) (args: string list) (pos: int) : Result<LineColumn, TemplateError> =
        let mutable width = None
        let mutable unit = None
        let mutable barStyle = Progress.blocks
        let mutable spinner = Spinner.dots
        let mutable bad = None

        let takesUnit = (name = "pos" || name = "len" || name = "rate")

        for a in args do
            match tryInt a with
            | Some n when name <> "spinner" -> width <- Some n
            | _ ->
                match a, name with
                | "bytes", _ when takesUnit -> unit <- Some Bytes
                | "items", _ when takesUnit -> unit <- Some Items
                | "blocks", "bar" -> barStyle <- Progress.blocks
                | "ascii", "bar" -> barStyle <- Progress.ascii
                | _, "spinner" ->
                    match Spinner.tryName a with
                    | Some s -> spinner <- s
                    | None -> bad <- Some a
                | _ -> bad <- Some a

        let baseColumn =
            match name with
            | "msg"
            | "message" -> Some Message
            | "spinner" -> Some(Spin spinner)
            | "bar" -> Some(Bar(barStyle, width))
            | "percent" -> Some Percent
            | "pos" -> Some Position
            | "len" -> Some Length
            | "eta" -> Some Eta
            | "elapsed" -> Some Elapsed
            | "rate" -> Some Rate
            | _ -> None

        match baseColumn, bad with
        | None, _ -> Error(UnknownField(name, pos))
        | Some _, Some a -> Error(BadArgument(name, a, pos))
        | Some c, None ->
            let c =
                match unit with
                | Some u -> As(u, c)
                | None -> c

            match name, width with
            | "bar", _
            | _, None -> Ok c
            | _, Some n -> Ok(Fixed(n, c))

    // Fields stand in as private-use characters while the markup around them is parsed.
    let private marker (i: int) : char = char (0xE000 + i)

    /// Read a template such as `{spinner} {msg:12} {bar:30} {pos:bytes}/{len:bytes} [dim]{rate} eta {eta}[/]`.
    ///
    /// - Fields: `{msg}`, `{spinner}`, `{bar}`, `{percent}`, `{pos}`, `{len}`, `{eta}`, `{elapsed}`, `{rate}`.
    /// - Arguments follow a colon, separated by commas: a number is a fixed width (the bar's width for
    ///   `{bar:30}`), `bytes` or `items` sets the unit of `pos`, `len` and `rate`, `ascii` or `blocks` picks the
    ///   bar glyphs and a spinner name (`{spinner:line}`) picks the frames.
    /// - `{{` and `}}` are literal braces. Everything else is markup (see `Markup`): `[dim]...[/]` styles the
    ///   columns and text it surrounds.
    let ofTemplate (template: string) : Result<LineColumn list, TemplateError> =
        match tokenise template with
        | Error e -> Error e
        | Ok toks ->
            let fields = ResizeArray<LineColumn>()
            let mutable err = None
            let sb = System.Text.StringBuilder()

            for t in toks do
                match t with
                | TLit s -> sb.Append s |> ignore
                | TField(name, args, pos) ->
                    if err.IsNone then
                        match field name args pos with
                        | Ok c ->
                            sb.Append(marker fields.Count) |> ignore
                            fields.Add c
                        | Error e -> err <- Some e

            match err with
            | Some e -> Error e
            | None ->
                match Markup.tryParse (sb.ToString()) with
                | Error e -> Error(BadMarkup(Markup.describe e))
                | Ok spans ->
                    let styled (st: Style) (c: LineColumn) = if st = Style.empty then c else Styled(st, c)

                    let cols =
                        spans
                        |> List.collect (fun span ->
                            match span.Icon with
                            | Some sym -> [ styled span.Style (Icon sym) ]
                            | None ->
                                let parts = ResizeArray<LineColumn>()
                                let lit = System.Text.StringBuilder()

                                let flush () =
                                    if lit.Length > 0 then
                                        parts.Add(styled span.Style (Text(lit.ToString())))
                                        lit.Clear() |> ignore

                                for ch in span.Text do
                                    let k = int ch - 0xE000

                                    if k >= 0 && k < fields.Count then
                                        flush ()
                                        parts.Add(styled span.Style fields.[k])
                                    else
                                        lit.Append ch |> ignore

                                flush ()
                                List.ofSeq parts)

                    Ok cols

    /// A short description of a template error, with its position.
    let describe (e: TemplateError) : string =
        match e with
        | UnknownField(n, p) -> "unknown field '" + n + "' at " + string p
        | BadArgument(f, a, p) -> "bad argument '" + a + "' for '" + f + "' at " + string p
        | UnclosedField p -> "'{' at " + string p + " is never closed"
        | StrayBrace p -> "stray '}' at " + string p + " (write '}}' for a literal brace)"
        | BadMarkup m -> m

    /// Like `ofTemplate`, but throws `ArgumentException` on a bad template. For fixed templates in your own
    /// code, where a typo should fail on the first run.
    let template (template: string) : LineColumn list =
        match ofTemplate template with
        | Ok c -> c
        | Error e -> invalidArg "template" (describe e)

    /// The line `Driver.track` draws for a known length: `copy [█████░░░░░] 3/5 eta 0:04`.
    let tracked: LineColumn list = template "{msg} {bar} {pos}/{len} eta {eta}"

    /// The line `Driver.track` draws for an unknown length: `⠋ reading 42 (7.3/s)`.
    let counter: LineColumn list = template "{spinner} {msg} {pos} ({rate})"

    /// `tracked` when the length is known, otherwise `counter`.
    let defaultTrack (len: int64 option) : LineColumn list =
        match len with
        | Some _ -> tracked
        | None -> counter
