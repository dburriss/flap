namespace Flap

open Flap.Console

[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module ParseError =
    /// The message to show the user, with the error label (`error:`, the theme's `Failure` style, bold) and the
    /// tip label (`tip:`, `Tip`) from the messages of `ctx`, in its theme, wrapped to its width. The theme should
    /// already be converted to the terminal's colour level (see `Theme.downgrade`); `Theme.plain` gives plain
    /// text. The usage line and requested help are drawn here: help with `renderer` (`App.helpRenderer`; `None` =
    /// the built-in layout), usage with the labels of the messages. Version and other output text is returned as
    /// built. Any reasons inside the error were built when it was raised, with the app's own messages.
    let renderUsing (renderer: HelpRenderer option) (ctx: HelpContext) (e: ParseError) : string =
        let m, theme = ctx.Messages, ctx.Theme
        // Bold on top of the theme's style; nothing at all for a theme that styles nothing (colour off).
        let err = Style.render (if theme.Failure = Style.empty then Style.empty else Style.bold theme.Failure) m.LabelError
        let tip = Style.render theme.Tip m.LabelTip
        let usage (u: ErrorUsage) = Help.renderUsage m theme ctx.Width u.Usage
        match e with
        | DisplayHelp r -> (defaultArg renderer Help.renderPage) ctx r.Page
        | DisplayVersion t -> t
        | DisplayOutput t -> t
        | DefinitionError d -> err + " " + m.ErrInvalidDefinition d
        | MissingRequired(args, u) ->
            err + " " + m.ErrRequired args.Length + "\n"
            + (args |> List.map (fun a -> "  " + a) |> String.concat "\n")
            + "\n\n" + usage u
        | UnknownArgument(a, s, t, u) ->
            err + " " + m.ErrUnexpectedArgument a
            + (match s with
               | Some s -> "\n\n  " + tip + " " + m.TipSimilarArgument s
               | None -> "")
            + (match t with
               | Some t -> (if s.IsSome then "\n  " else "\n\n  ") + tip + " " + t
               | None -> "")
            + "\n\n" + usage u
        | UnknownSubcommand(a, s, u) ->
            err + " " + m.ErrUnrecognizedSubcommand a
            + (match s with
               | Some s -> "\n\n  " + tip + " " + m.TipSimilarSubcommand s
               | None -> "")
            + "\n\n" + usage u
        | AmbiguousSubcommand(a, cs, u) -> err + " " + m.ErrAmbiguousSubcommand a cs + "\n\n" + usage u
        | ResponseFileError(p, r, u) -> err + " " + m.ErrResponseFile p r + "\n\n" + usage u
        | AmbiguousArgument(a, cs, u) -> err + " " + m.ErrAmbiguousArgument a cs + "\n\n" + usage u
        | MissingValue(a, u) -> err + " " + m.ErrValueRequired a + "\n\n" + usage u
        | InvalidValue(a, v, r, s, u) ->
            err + " " + m.ErrInvalidValue a v r
            + (match s with
               | Some s -> "\n\n  " + tip + " " + m.TipSimilarValue s
               | None -> "")
            + "\n\n" + usage u
        | TooManyValues(a, v, u) -> err + " " + m.ErrUnexpectedValue a v + "\n\n" + usage u
        | TooFewValues(a, u) -> err + " " + m.ErrMoreValues a + "\n\n" + usage u
        | RequiresEquals(a, s, u) -> err + " " + m.ErrEqualsNeeded a + "\n\n  " + tip + " " + m.TipUse s + "\n\n" + usage u
        | ArgumentConflict(a, o, u) -> err + " " + m.ErrConflict a o + "\n\n" + usage u
        | MissingRequiredBy(a, r, u) -> err + " " + m.ErrRequiresAlso a r + "\n\n" + usage u
        | MissingRequiredIf(a, r, u) -> err + " " + m.ErrRequiredIf a r + "\n\n" + usage u
        | ExclusiveConflict(a, u) -> err + " " + m.ErrExclusive a + "\n\n" + usage u
        | MissingSubcommand u -> err + " " + m.ErrSubcommandRequired + "\n\n" + usage u
        | GroupConflict(g, u) -> err + " " + m.ErrGroupConflict g + "\n\n" + usage u
        | GroupRequired(g, u) -> err + " " + m.ErrGroupRequired g + "\n\n" + usage u
        | Custom(msg, t, u) ->
            err + " " + msg
            + (match t with
               | Some t -> "\n\n  " + tip + " " + t
               | None -> "")
            + "\n\n" + usage u

    /// `renderUsing` with the built-in help layout.
    let renderMessages (m: Messages) (theme: Theme) (e: ParseError) : string =
        renderUsing None { Theme = theme; Width = None; Messages = m } e

    /// `renderMessages` with the English messages: `error:` (the theme's `Failure` style, bold) and `tip:`
    /// (`Tip`) prefixes in `theme`.
    let renderThemed (theme: Theme) (e: ParseError) : string = renderMessages Messages.english theme e

    /// Add a `tip:` line to an app-raised error (`Custom`). Other errors are returned unchanged.
    let withTip (tip: string) (e: ParseError) : ParseError =
        match e with
        | Custom(m, _, u) -> Custom(m, Some tip, u)
        | other -> other

    /// The message to show the user, optionally coloured (`error:` and `tip:` prefixes) in the default theme.
    /// See `renderThemed`.
    let renderWith (colour: bool) (e: ParseError) : string =
        renderThemed (if colour then Theme.defaultTheme else Theme.plain) e

    /// The message to show the user (help/version text, or an `error:` message), uncoloured.
    let render (e: ParseError) : string = renderWith false e

    /// clap-compatible exit code: 0 for help/version, 2 for usage errors.
    let exitCode (e: ParseError) : int =
        match e with
        | DisplayHelp _
        | DisplayVersion _
        | DisplayOutput _ -> 0
        | _ -> 2
