namespace Flap

open System
open System.Threading
open System.Threading.Tasks

/// The checks of a command tree: everything `Command.check` and `App.check` report except the rules about the
/// root's own settings.
module internal CommandCheck =

    let private dups (xs: 'a list) =
        xs |> List.countBy id |> List.filter (fun (_, n) -> n > 1) |> List.map fst

    let private flagNames (a: Arg) : string list =
        (Arg.shortNames a |> List.map (fun s -> "-" + string s))
        @ (Arg.longNames a |> List.map (fun l -> "--" + l))

    // `inherited` are the global args visible to `c` from its ancestors, as the parser sees them.
    let rec private checkWith (inherited: Arg list) (c: Command) : string list =
        let ids = c.Args |> List.map (fun a -> a.Id)
        let shorts = c.Args |> List.collect Arg.shortNames
        let longs = c.Args |> List.collect Arg.longNames
        let positions = c.Args |> List.choose (fun a -> a.Index)
        let known = set ids
        let groupIds = ArgGroup.all c |> List.map (fun g -> g.GroupId) |> set
        let refs =
            c.Args
            |> List.collect (fun a ->
                (a.Requires @ a.ConflictsWith @ a.RequiredUnless @ a.OverridesWith)
                |> List.filter (fun r -> not (known.Contains r) && not (groupIds.Contains r))
                |> List.map (fun r -> c.Name + ": arg '" + a.Id + "' references unknown arg '" + r + "'"))
        // Conditions compare values, so they name args (not groups); `requiredUnlessAll` / `requiresIf` targets may be groups.
        let condRefs =
            let argRef (a: Arg) (what: string) (id: string) =
                if id = a.Id then
                    [ c.Name + ": arg '" + a.Id + "' uses itself in " + what ]
                elif known.Contains id then
                    []
                elif groupIds.Contains id then
                    [ c.Name + ": arg '" + a.Id + "' uses group '" + id + "' in " + what + ", which needs an arg" ]
                else
                    [ c.Name + ": arg '" + a.Id + "' references unknown arg '" + id + "' in " + what ]
            let targetRef (a: Arg) (what: string) (id: string) =
                if id = a.Id then [ c.Name + ": arg '" + a.Id + "' uses itself in " + what ]
                elif known.Contains id || groupIds.Contains id then []
                else [ c.Name + ": arg '" + a.Id + "' references unknown arg '" + id + "' in " + what ]
            c.Args
            |> List.collect (fun a ->
                (a.RequiredIfEq |> List.collect (List.collect (fun (id, _) -> argRef a "requiredIfEq" id)))
                @ (a.RequiredUnlessAll |> List.collect (targetRef a "requiredUnlessAll"))
                @ (a.RequiresIf |> List.collect (fun (_, id) -> targetRef a "requiresIf" id))
                @ (a.DefaultIf |> List.collect (fun (id, _, _) -> argRef a "defaultValueIf" id)))
        // A condition value must be one the compared arg can have.
        let condValues =
            let findArg id = c.Args |> List.tryFind (fun x -> x.Id = id)
            let bad (owner: Arg) (what: string) (other: Arg option) (v: string) =
                match other with
                | Some o when not o.PossibleValues.IsEmpty && (Arg.tryFindValue o v).IsNone ->
                    [ c.Name + ": arg '" + owner.Id + "' uses " + what + " value '" + v + "' for arg '" + o.Id
                      + "', which is not one of: " + (Arg.visibleValues o |> List.map (fun pv -> pv.Name) |> String.concat ", ") ]
                | _ -> []
            c.Args
            |> List.collect (fun a ->
                (a.RequiredIfEq |> List.collect (List.collect (fun (id, v) -> bad a "requiredIfEq" (findArg id) v)))
                @ (a.RequiresIf |> List.collect (fun (v, _) -> bad a "requiresIf" (Some a) v))
                @ (a.DefaultIf |> List.collect (fun (id, v, _) -> match v with Some v -> bad a "defaultValueIf" (findArg id) v | None -> [])))
        // A `defaultValueIf` default goes through the same checks as `defaultValue`.
        let badCondDefaults =
            c.Args
            |> List.collect (fun a ->
                a.DefaultIf
                |> List.collect (fun (_, _, d) ->
                    (match a.Delimiter with
                     | Some sep -> d.Split sep |> List.ofArray
                     | None -> [ d ])
                    |> List.choose (fun v ->
                        match Arg.checkValue a v with
                        | Error e -> Some(c.Name + ": defaultValueIf default '" + v + "' for arg '" + a.Id + "' is invalid: " + e)
                        | Ok() -> None)))
        // A value from `defaultValueIf` or `defaultValue` would satisfy the requirement before it is checked.
        let requiredWithCondDefault =
            c.Args
            |> List.filter (fun a ->
                (not a.RequiredIfEq.IsEmpty || not a.RequiredUnlessAll.IsEmpty || a.Required)
                && not a.DefaultIf.IsEmpty)
            |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' is required and has a defaultValueIf rule; use one or the other")
        let condRequiredWithDefault =
            c.Args
            |> List.filter (fun a -> (not a.RequiredIfEq.IsEmpty || not a.RequiredUnlessAll.IsEmpty) && Arg.hasDefault a)
            |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' is conditionally required and has a default value; use one or the other")
        // An exclusive arg stands alone, so it cannot also need something else or be needed by something else.
        let exclusive =
            let exclusiveIds = c.Args |> List.filter (fun a -> a.Exclusive) |> List.map (fun a -> a.Id)
            let own =
                c.Args
                |> List.filter (fun a -> a.Exclusive)
                |> List.collect (fun a ->
                    (if a.Required then [ c.Name + ": arg '" + a.Id + "' is exclusive and required; an exclusive arg is used alone" ] else [])
                    @ (if not a.RequiredIfEq.IsEmpty || not a.RequiredUnlessAll.IsEmpty || not a.RequiredUnless.IsEmpty then
                           [ c.Name + ": arg '" + a.Id + "' is exclusive and conditionally required; an exclusive arg is used alone" ]
                       else
                           [])
                    @ (if not a.Requires.IsEmpty || not a.RequiresIf.IsEmpty then
                           [ c.Name + ": arg '" + a.Id + "' is exclusive but requires another arg; an exclusive arg is used alone" ]
                       else
                           [])
                    @ (if a.Global then [ c.Name + ": arg '" + a.Id + "' is exclusive and global; globals are exempt from exclusivity" ] else []))
            let needed =
                c.Args
                |> List.collect (fun a ->
                    (a.Requires @ (a.RequiresIf |> List.map snd))
                    |> List.filter (fun r -> List.contains r exclusiveIds)
                    |> List.map (fun r -> c.Name + ": arg '" + a.Id + "' requires '" + r + "', which is exclusive"))
            own @ needed
        let positional =
            let sorted = positions |> List.sort
            if sorted <> List.init sorted.Length (fun i -> i + 1) then
                [ c.Name + ": positional indexes must be contiguous starting at 1" ]
            else
                []
        let trailing =
            let last = positions |> List.sortDescending |> List.tryHead
            c.Args
            |> List.filter (fun a -> a.TrailingVarArg)
            |> List.collect (fun a ->
                (if a.Index.IsNone || a.Index <> last then
                     [ c.Name + ": trailingVarArg arg '" + a.Id + "' must be the last positional" ]
                 else
                     [])
                @ (if a.MaxValues <= 1 then
                       [ c.Name + ": trailingVarArg arg '" + a.Id + "' must accept multiple values" ]
                   else
                       []))
        let noSpec =
            c.Args
            |> List.filter (fun a -> a.Index.IsNone && a.Short.IsNone && a.Long.IsNone)
            |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' has no short, long or index")
        let badDefaults =
            c.Args
            |> List.collect (fun a ->
                match Arg.defaultOf a with
                | None -> []
                | Some d ->
                    let pieces =
                        match a.Delimiter with
                        | Some sep -> d.Split sep |> List.ofArray
                        | None -> [ d ]
                    pieces
                    |> List.choose (fun v ->
                        if not a.PossibleValues.IsEmpty && (Arg.tryFindValue a v).IsNone then
                            Some(
                                c.Name + ": default '" + v + "' for arg '" + a.Id + "' is not one of: "
                                + (Arg.visibleValues a |> List.map (fun pv -> pv.Name) |> String.concat ", ")
                            )
                        else
                            match Arg.checkValue a v with
                            | Error e -> Some(c.Name + ": default '" + v + "' for arg '" + a.Id + "' is invalid: " + e)
                            | Ok() -> None))
        // A spelling (name or alias, ignoring case with `ignoreCase`) may only belong to one possible value.
        let duplicateValues =
            c.Args
            |> List.collect (fun a ->
                let key (x: string) = if a.IgnoreCase then x.ToLowerInvariant() else x
                a.PossibleValues
                |> List.collect (fun pv -> pv.Name :: pv.Aliases)
                |> List.groupBy key
                |> List.filter (fun (_, xs) -> xs.Length > 1)
                |> List.map (fun (_, xs) ->
                    c.Name + ": arg '" + a.Id + "' lists the possible value '" + xs.Head + "' more than once"
                    + (if a.IgnoreCase then " (ignoring case)" else "")
                    + " (as a name or an alias)"))
        // A default is applied before required args are checked, so `required` would never fire.
        let requiredWithDefault =
            c.Args
            |> List.filter (fun a -> a.Required && Arg.hasDefault a)
            |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' is required and has a default value; use one or the other")
        let bothDefaults =
            c.Args
            |> List.filter (fun a -> a.Default.IsSome && a.DefaultFactory.IsSome)
            |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' has both defaultValue and defaultWith; use one or the other")
        // Positionals are filled in order, so one that takes unbounded values leaves nothing for later ones.
        let afterUnbounded =
            let sorted = c.Args |> List.filter (fun a -> a.Index.IsSome) |> List.sortBy (fun a -> a.Index.Value)
            match sorted |> List.tryFindIndex (fun a -> a.MaxValues = System.Int32.MaxValue) with
            | Some i when i < sorted.Length - 1 ->
                sorted
                |> List.skip (i + 1)
                |> List.map (fun a ->
                    c.Name + ": positional '" + a.Id + "' comes after '" + sorted.[i].Id
                    + "', which takes unbounded values, so it can never be filled")
            | _ -> []
        // A user arg with the built-in -h/--help or -V/--version name silently replaces the built-in one.
        let shadowsBuiltins =
            let builtins =
                (if c.HelpFlag then [ "-h", "help", "Command.disableHelpFlag"; "--help", "help", "Command.disableHelpFlag" ] else [])
                @ (if Help.hasVersion c then
                       [ "-V", "version", "Command.disableVersionFlag"; "--version", "version", "Command.disableVersionFlag" ]
                   else
                       [])
            c.Args
            |> List.collect (fun a ->
                builtins
                |> List.filter (fun (n, _, _) -> List.contains n (flagNames a))
                |> List.map (fun (n, what, fix) ->
                    c.Name + ": arg '" + a.Id + "' uses '" + n + "', which hides the built-in " + what
                    + " flag; use " + fix + " to replace it"))
        let shadowsWindowsHelp =
            if c.WindowsHelp && c.HelpFlag then
                c.Args
                |> List.filter (fun a -> List.contains "-?" (flagNames a))
                |> List.map (fun a ->
                    c.Name + ": arg '" + a.Id + "' uses '-?', which hides the Windows-style help alias enabled by"
                    + " Command.windowsHelp; use another short name or leave windowsHelp out")
            else
                []
        // An inherited global whose flag a different arg here reuses is unreachable in this command.
        let shadowsGlobals =
            inherited
            |> List.filter (fun g -> not (List.contains g.Id ids))
            |> List.collect (fun g ->
                c.Args
                |> List.collect (fun a ->
                    flagNames a
                    |> List.filter (fun n -> List.contains n (flagNames g))
                    |> List.map (fun n ->
                        c.Name + ": arg '" + a.Id + "' uses '" + n + "', which is already used by global arg '" + g.Id + "'")))
        let negatedNames (a: Arg) =
            if a.Negatable then Arg.longNames a |> List.map (fun l -> "no-" + l) else []
        let negatable =
            c.Args
            |> List.filter (fun a -> a.Negatable)
            |> List.collect (fun a ->
                if a.Index.IsSome || a.Action <> SetTrue then
                    [ c.Name + ": arg '" + a.Id + "' is negatable but is not a boolean flag (use Arg.flag)" ]
                elif a.Long.IsNone then
                    [ c.Name + ": arg '" + a.Id + "' is negatable but has no long name, so there is no --no- form" ]
                else
                    // `--no-x` must not already mean something else here, or in the global args it sees.
                    (c.Args @ (inherited |> List.filter (fun g -> not (List.contains g.Id ids))))
                    |> List.filter (fun o -> o.Id <> a.Id)
                    |> List.collect (fun o ->
                        negatedNames a
                        |> List.filter (fun n -> List.contains n (Arg.longNames o))
                        |> List.map (fun n ->
                            c.Name + ": arg '" + a.Id + "' is negatable, but '--" + n + "' is already used by arg '" + o.Id + "'")))
        // An inherited negatable global takes `--no-x` in this command too, so an arg here cannot use that name.
        let shadowsNegated =
            inherited
            |> List.filter (fun g -> g.Negatable && not (List.contains g.Id ids))
            |> List.collect (fun g ->
                c.Args
                |> List.collect (fun a ->
                    negatedNames g
                    |> List.filter (fun n -> List.contains n (Arg.longNames a))
                    |> List.map (fun n ->
                        c.Name + ": arg '" + a.Id + "' uses '--" + n + "', which is the negated form of global arg '" + g.Id + "'")))
        let overrides =
            c.Args
            |> List.filter (fun a -> a.Index.IsSome && not a.OverridesWith.IsEmpty)
            |> List.map (fun a -> c.Name + ": positional '" + a.Id + "' cannot use overridesWith")
        let optionalValues =
            c.Args
            |> List.collect (fun a ->
                (if a.RequireEquals && (a.Index.IsSome || not (Arg.takesValue a)) then
                     [ c.Name + ": arg '" + a.Id + "' uses requireEquals but is not an option that takes a value" ]
                 else
                     [])
                @ (match a.DefaultMissing with
                   | None -> []
                   | Some _ when a.Index.IsSome || not (Arg.takesValue a) ->
                       [ c.Name + ": arg '" + a.Id + "' has a default missing value but is not an option that takes a value" ]
                   | Some _ when a.MinValues > 0 || a.MaxValues <> 1 ->
                       [ c.Name + ": arg '" + a.Id + "' has a default missing value, so it must take 0 or 1 values (numArgs 0 1)" ]
                   | Some d ->
                       (match a.Delimiter with
                        | Some sep -> d.Split sep |> List.ofArray
                        | None -> [ d ])
                       |> List.choose (fun v ->
                           match Arg.checkValue a v with
                           | Error e ->
                               Some(c.Name + ": default missing value '" + v + "' for arg '" + a.Id + "' is invalid: " + e)
                           | Ok() -> None)))
        // Long help of a hidden arg is never shown.
        let hiddenLongHelp =
            c.Args
            |> List.filter (fun a -> a.LongHelp.IsSome && (a.Hidden || a.HideLongHelp))
            |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' has longHelp but is hidden from --help, so it is never shown; remove one of them")
        let subNames = c.Subcommands |> List.collect Help.commandNames
        let stopWithoutPositional =
            if c.StopAtFirstPositional && positions.IsEmpty && c.Subcommands.IsEmpty && not c.AllowExternalSubcommands then
                [ c.Name + ": stopAtFirstPositional has no positional to stop at; add a positional that takes several values" ]
            else
                []
        let multicallErrors =
            [ (if c.SubcommandPrecedenceOverArg && c.Subcommands.IsEmpty then
                   [ c.Name + ": subcommandPrecedenceOverArg needs subcommands" ]
               else
                   [])
              (if c.ArgsConflictWithSubcommands then
                   let own = c.Args |> List.filter (fun a -> not a.Global)
                   (if c.Subcommands.IsEmpty then [ c.Name + ": argsConflictWithSubcommands needs subcommands" ] else [])
                   @ (if own.IsEmpty && not c.Subcommands.IsEmpty then [ c.Name + ": argsConflictWithSubcommands has no args of its own to conflict" ] else [])
                   @ (if c.DefaultSubcommand.IsSome then [ c.Name + ": argsConflictWithSubcommands cannot be combined with a default subcommand, which takes this command's options" ] else [])
                   @ (if own |> List.exists (fun a -> a.Required) && not c.SubcommandNegatesRequired then
                          [ c.Name + ": argsConflictWithSubcommands with required args needs subcommandNegatesRequired, otherwise no subcommand could ever be used" ]
                      else
                          [])
               else
                   []) ]
            |> List.concat
        let inferExternal =
            if c.InferSubcommands && c.AllowExternalSubcommands then
                [ c.Name + ": inferSubcommands cannot be combined with allowExternalSubcommands, since an external name would be read as a prefix of a subcommand" ]
            else
                []
        let defaultErrors =
            match c.DefaultSubcommand with
            | None -> []
            | Some d ->
                let own = c.Name + ": default subcommand '" + d + "' "
                match c.Subcommands |> List.tryFind (fun s -> s.Name = d) with
                | None -> [ own + "is not one of its subcommands" ]
                | Some sub ->
                    (if c.SubcommandRequired then [ own + "cannot be combined with subcommandRequired" ] else [])
                    @ (if c.ArgRequiredElseHelp then [ own + "cannot be combined with argRequiredElseHelp" ] else [])
                    @ (if c.AllowExternalSubcommands then [ own + "cannot be combined with allowExternalSubcommands" ] else [])
                    @ (let rootFlags = c.Args @ inherited |> List.collect flagNames
                       sub.Args
                       |> List.collect flagNames
                       |> List.filter (fun f -> List.contains f rootFlags)
                       |> List.distinct
                       |> List.map (fun f -> own + "has an arg '" + f + "' that '" + c.Name + "' also takes, so the root would read it"))
        // Standard input can only be read once.
        let stdinReaders =
            match
                (inherited |> List.filter (fun g -> not (List.contains g.Id ids))) @ c.Args
                |> List.filter (fun a -> a.ReadsStdin)
            with
            | _ :: _ :: _ as xs ->
                [ c.Name + ": args " + (xs |> List.map (fun a -> "'" + a.Id + "'") |> String.concat ", ")
                  + " can all read standard input ('-'), but it can only be read once" ]
            | _ -> []
        // Two args of one command read from the same config key; or a key that is empty.
        let configKeys =
            let keyed = c.Args |> List.choose (fun a -> Config.candidateKeys [] false a |> List.tryHead |> Option.map (fun k -> a, k))
            (keyed
             |> List.map snd
             |> dups
             |> List.map (fun k ->
                 let owners = keyed |> List.filter (fun (_, x) -> x = k) |> List.map (fun (a, _) -> "'" + a.Id + "'")
                 c.Name + ": args " + String.concat ", " owners + " read the same config key '" + k + "'"))
            @ (c.Args
               |> List.filter (fun a -> match a.ConfigKey with Some k -> (Config.normalize k) = "" | None -> false)
               |> List.map (fun a -> c.Name + ": arg '" + a.Id + "' has an empty config key"))
        let mine =
            (dups ids |> List.map (fun d -> c.Name + ": duplicate arg id '" + d + "'"))
            @ (dups shorts |> List.map (fun d -> c.Name + ": duplicate short '-" + string d + "'"))
            @ (dups longs |> List.map (fun d -> c.Name + ": duplicate long '--" + d + "'"))
            @ (dups positions |> List.map (fun d -> c.Name + ": duplicate positional index " + string d))
            @ (dups subNames |> List.map (fun d -> c.Name + ": duplicate subcommand name or alias '" + d + "'"))
            @ stopWithoutPositional @ multicallErrors @ inferExternal @ defaultErrors @ refs @ positional @ trailing @ afterUnbounded @ noSpec @ duplicateValues @ badDefaults @ bothDefaults @ requiredWithDefault
            @ exclusive @ condRefs @ condValues @ badCondDefaults @ requiredWithCondDefault @ condRequiredWithDefault
            @ stdinReaders @ shadowsBuiltins @ shadowsWindowsHelp @ shadowsGlobals @ negatable @ shadowsNegated @ overrides @ optionalValues @ hiddenLongHelp @ configKeys
        let forSubs = (inherited |> List.filter (fun g -> not (List.contains g.Id ids))) @ (c.Args |> List.filter (fun a -> a.Global))
        // A passthrough does not inherit the globals, so its flags may reuse their names.
        mine @ (c.Subcommands |> List.collect (fun s -> checkWith (if s.Passthrough then [] else forSubs) (Help.inheritFrom c s)))

    /// The problems of a command tree (the rules that do not involve the app's settings).
    let tree (c: Command) : string list = checkWith [] c

/// A program as a whole: the settings only the root has (`App.theme`, `App.envPrefix`, `App.responseFiles`, ...),
/// and everything that parses or runs it (`App.tryParse`, `App.run`, ...). Build the tree with `Command` and lift
/// it once with `App.ofCommand`:
///
///     Command.create "app" |> Command.arg ... |> Command.subcommand ...
///     |> App.ofCommand |> App.theme Theme.winter |> App.run argv
///
/// A subcommand is a plain `Command`: it has no field for these settings, so it cannot be given one by mistake.
/// `Command.tryParse` and `Command.run` take a plain `Command` and stand for `App.ofCommand` followed by the `App`
/// function, for programs that need none of the settings.
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module App =

    /// The options of a program that sets none of them: no environment prefix, no response files, English messages.
    let defaultOptions: AppOptions = Defaults.options

    /// The look of a program that sets none of it: the default theme, automatic colour, no help width.
    let defaultLook: Look = Defaults.look

    /// The program whose root is `cmd`, with the default options and look.
    let ofCommand (cmd: Command) : App = Defaults.app cmd

    /// The root command of the program.
    let command (app: App) : Command = app.Command

    /// Change the command tree (add an arg, a subcommand, ...): `app |> App.map (Command.arg a)`. With
    /// `envPrefix` the variable names of anything new are filled in.
    let map (f: Command -> Command) (app: App) : App =
        let c = f app.Command
        { app with
            Command =
                match app.Options.EnvPrefix with
                | Some prefix -> EnvPrefix.resolve prefix c
                | None -> c }

    /// Change the options (what the settings below set), for example `App.withOptions (fun o -> { o with ... })`.
    let withOptions (f: AppOptions -> AppOptions) (app: App) : App = { app with Options = f app.Options }

    /// Change the look for this app or a single run, as `Flap.Testing` and the terminal's width do.
    let withLook (f: Look -> Look) (app: App) : App = { app with Look = f app.Look }

    // ---- The look ----

    /// Choose when help and error output is coloured (default `ColourChoice.Auto`). `Always` wins over
    /// `NO_COLOR`.
    let colour (choice: ColourChoice) (app: App) : App = withLook (fun l -> { l with Colour = choice }) app

    /// Choose the colours of help, usage and error output: a `Flap.Console.Theme` such as `Theme.winter` or
    /// your own. Subcommands show their help in it too. The default is `Theme.defaultTheme`, the 16 standard
    /// colours. The theme is converted to what the terminal can show (see `Theme.downgrade`), and nothing is
    /// coloured when colour is off (see `colour`). With `ColourChoice.Always` the level the environment
    /// advertises is used, or 16 colours when it advertises none.
    let theme (t: Flap.Console.Theme) (app: App) : App = withLook (fun l -> { l with Theme = t }) app

    /// Let the end user choose the theme by name in the environment variable `name`, for example
    /// `MYAPP_THEME=winter` (see `Theme.names`; case-insensitive). A name that is not a theme is ignored. The
    /// variable wins over `theme`.
    let themeFromEnv (name: string) (app: App) : App = withLook (fun l -> { l with ThemeEnv = Some name }) app

    /// Wrap help text to `width` columns. Without it, `parse` wraps to the terminal width (at most 100) when
    /// stdout is a terminal, and the other parse functions do not wrap.
    let helpWidth (width: int) (app: App) : App = withLook (fun l -> { l with HelpWidth = Some width }) app

    /// Draw help yourself. `-h`, `--help` and `help <sub>` call `renderer` with the `HelpPage` of the command
    /// asked about (see `Help.page`) and a `HelpContext` with the theme, width and messages, and print what it
    /// returns. Subcommands use it too. Errors, usage lines in errors and `--version` are not drawn by it.
    /// `Help.renderPage` is the built-in renderer, so a custom one can fall back to it.
    let helpRenderer (renderer: HelpRenderer) (app: App) : App = withLook (fun l -> { l with HelpRenderer = Some renderer }) app

    // ---- The options ----

    /// The text Flap writes itself (help headings, `error:` and `tip:`, every parse error, notes and warnings)
    /// from a `Messages` record, such as `Messages.dutch`, or your own copy of `Messages.english` with some
    /// fields replaced. Subcommands use it too. The default is `Messages.english`, which is Flap's output
    /// unchanged. Set it before `withCompletionCommand`, whose texts it words.
    let messages (m: Messages) (app: App) : App = withOptions (fun o -> { o with Messages = Some m }) app

    /// The messages of an app: the record set with `messages`, or `Messages.english`. Draw an error that
    /// `tryParse` returned with `ParseError.renderMessages (App.messagesOf app) theme error`; `parse` and `run`
    /// do that themselves.
    let messagesOf (app: App) : Messages = Defaults.messagesOf app.Options

    /// Give every option and flag an environment variable named from `prefix`: `App.envPrefix "MYAPP"` makes
    /// `--port` read `MYAPP_PORT`, `--dry-run` read `MYAPP_DRY_RUN`, and `remote add --url` read
    /// `MYAPP_REMOTE_ADD_URL` (the subcommand path, then the long name or id; upper case, `-` as `_`). A global
    /// arg has one variable, named from the command that declares it. An explicit `Arg.env` wins and `Arg.noEnv`
    /// opts out; positionals and `-h` / `-V` get none. Help, man pages and the spec show the names as `[env: ..]`
    /// (`Arg.hideEnv` hides them). `App.check` reports two args with the same variable, and one that would be the
    /// completion variable (`MYAPP_COMPLETE`). The names are filled in now, so the tree you get from
    /// `App.command` has them; later `App.map` calls keep doing it.
    let envPrefix (prefix: string) (app: App) : App =
        { app with
            Options = { app.Options with EnvPrefix = Some prefix }
            Command = EnvPrefix.resolve prefix app.Command }

    /// What to do with config keys that match no arg: `UnknownConfigKeys.Ignore` (the default), `Warn` (the parse
    /// works; `parseIn` and `parseWithConfigFiles` print a warning per key) or `Reject` (`tryParseIn` with a
    /// config fails and names the key and its origin).
    let configUnknownKeys (mode: UnknownConfigKeys) (app: App) : App = withOptions (fun o -> { o with ConfigUnknown = mode }) app

    /// Read `@file` words as response files (javac, MSBuild, System.CommandLine): a word that starts with `prefix`
    /// (usually `"@"`) is replaced by the lines of that file, one argument per line (empty lines are skipped; no
    /// quoting). Files may name files, up to 8 deep (`responseFilesWithDepth`); a file that includes itself, is
    /// nested too deeply or cannot be read is a `ResponseFileError`. `@@x` is the literal word `@x`, a lone `@` is a
    /// word, and nothing after a `--` is expanded (in a file, a `--` also ends expansion for the rest of the
    /// line). Expansion happens before parsing, so the words of a file may be any option or value. Off by default.
    /// The parse stays pure: `App.tryParse*` do not read files (call `App.expandResponseFiles` with your reader),
    /// while `App.parse`, `run` and `parseWithConfigFiles` read the real files. `App.check` rejects an empty
    /// prefix or one that starts with `-`.
    let responseFiles (prefix: string) (app: App) : App =
        withOptions (fun o -> { o with ResponseFiles = Some { Prefix = prefix; MaxDepth = 8 } }) app

    /// `responseFiles` with another nesting limit (1 = files may not name files).
    let responseFilesWithDepth (prefix: string) (maxDepth: int) (app: App) : App =
        withOptions (fun o -> { o with ResponseFiles = Some { Prefix = prefix; MaxDepth = maxDepth } }) app

    /// Busybox style (clap's `multicall`): the program name picks the subcommand. A binary called `ls` (a symlink or
    /// copy of `app`) runs `app ls` and shows `Usage: ls`. `App.forProgram argv0 app` returns the app to parse: the
    /// matching subcommand (by name or alias, directory and `.exe` ignored) promoted to the root, with the root's
    /// globals, options, look and version, or `app` itself when the program name is the root's or matches
    /// nothing. It is pure; `App.parse`, `run`, `runTask` and `parseWithConfigFiles` call it with the real
    /// `argv[0]` (.NET). Help, completion scripts, man pages and the JSON spec of an applet are those functions
    /// applied to `App.forProgram "ls" app`. Off by default; `App.check` rejects it on a program without
    /// subcommands.
    let multicall (app: App) : App = withOptions (fun o -> { o with Multicall = true }) app

    /// Add a `completion <shell>` subcommand that prints the completion script for the chosen shell
    /// (`Completions.generate`), or how to install it with `--instructions`. Shell names are possible values
    /// with descriptions; the script uses the command's name. The text comes back from `tryParse` as
    /// `Error(DisplayOutput text)` (exit code 0) and `parse` prints it, like help and version. The tree is
    /// complete when you call this on an `App`, and the texts are worded with the app's messages (set
    /// `App.messages` before it). A second call replaces the first.
    let withCompletionCommandWith (f: CompletionOptions -> CompletionOptions) (app: App) : App =
        let c = app.Command
        let defaults =
            { Name = "completion"
              Hidden = false
              Shells = [ Bash; Zsh; Fish; PowerShell; Nushell; Elvish ]
              About = None }
        let o = f defaults
        let m = Defaults.messagesOf app.Options
        let shellArg =
            Arg.create "shell"
            |> Arg.positional 1
            |> Arg.required
            |> Arg.valueName "SHELL"
            |> Arg.help m.CompletionShellHelp
            |> Arg.possibleValuesWith (
                o.Shells
                |> List.map (fun s -> PossibleValue.create (Completions.shellName s) |> PossibleValue.help (Completions.shellDescription s))
            )
        let instructions =
            Arg.create "instructions"
            |> Arg.noEnv
            |> Arg.noConfig
            |> Arg.long "instructions"
            |> Arg.flag
            |> Arg.help m.CompletionInstructionsHelp
        let installing =
            m.CompletionInstalling + "\n"
            + (o.Shells
               |> List.map (fun s ->
                   let text = Completions.installWith o.Name s c
                   "  " + Completions.shellName s + ":\n" + (text.Split '\n' |> Array.map (fun l -> if l = "" then l else "    " + l) |> String.concat "\n"))
               |> String.concat "\n\n")
        let sub =
            { Defaults.command o.Name with
                About = Some(o.About |> Option.defaultValue m.CompletionAbout)
                AfterHelp = Some installing
                HiddenCommand = o.Hidden
                Args = [ shellArg; instructions ] }
        let others = c.Subcommands |> List.filter (fun s -> match app.Options.Completion with Some old -> s.Name <> old.Name | None -> true)
        map (fun _ -> { c with Subcommands = others @ [ sub ] }) (withOptions (fun opts -> { opts with Completion = Some o }) app)

    /// `withCompletionCommandWith` with the defaults: named `completion`, visible, all shells.
    let withCompletionCommand (app: App) : App = withCompletionCommandWith id app

    /// Make this program a plugin of a host, so `app foo` can run it as `app-foo` (see `docs/explanation/plugins.md`).
    /// Pure, and Fable compatible. It does three things:
    ///
    /// - adds the hidden root flag `--flap-describe`: it skips the required args and `tryParse` returns
    ///   `Error(DisplayOutput json)` (`parse` prints it, exit code 0), where the JSON is
    ///   `{ "flapPlugin": 1, "host", "name", "version", "command": <what Docs.spec prints> }`;
    /// - when the host started it (`FLAP_PLUGIN_HOST` is the declared host **and** `FLAP_PLUGIN_NAME` is this
    ///   command's name; see `PluginHost.isFor`), usage, help and errors say `app foo` instead of `foo`;
    /// - then takes the host's theme from `FLAP_PLUGIN_THEME` (the `themeFromEnv` variable still wins over it,
    ///   and `PluginOptions.ownTheme` keeps the plugin's own theme). Colour follows `NO_COLOR` and
    ///   `CLICOLOR_FORCE`, as always.
    ///
    /// Without those variables the program works as a normal one. The description is made when the flag is
    /// given, so args and subcommands added later are in it. A second call replaces the first.
    let pluginWith (f: PluginOptions -> PluginOptions) (app: App) : App =
        let o = f { ForHost = ""; MinHostApi = None; OwnTheme = false }
        let describe =
            Arg.create PluginHost.describeFlag
            |> Arg.long PluginHost.describeFlag
            |> Arg.flag
            |> Arg.hidden
            |> Arg.noEnv
            |> Arg.noConfig
        let c = app.Command
        { app with
            Options = { app.Options with Plugin = Some o }
            // A second call replaces the flag it added; an arg of the app's own with that name stays, for `check`.
            Command =
                { c with Args = (c.Args |> List.filter (fun a -> not (a.Id = PluginHost.describeFlag && a.Hidden && a.Index.IsNone && a.Short.IsNone))) @ [ describe ] } }

    /// `pluginWith` for a plugin of `host`: `App.plugin "app"`.
    let plugin (host: string) (app: App) : App = pluginWith (PluginOptions.forHost host) app

    // Whether the host started this program as its plugin (`App.plugin`).
    let private asPlugin (env: string -> string option) (app: App) : PluginOptions option =
        app.Options.Plugin |> Option.filter (fun o -> PluginHost.isFor o.ForHost app.Command.Name env)

    // The name usage, help and errors use: `app foo` for a plugin its host started, the command's name otherwise.
    let internal programOf (env: string -> string option) (app: App) : string =
        match asPlugin env app with
        | Some o -> o.ForHost + " " + app.Command.Name
        | None -> app.Command.Name

    /// An error raised by the app in the parser's style: `error: <msg>`, then the usage line of the root command,
    /// worded with the app's messages. The usage line is drawn when the error is rendered, in the theme of the
    /// stream. Add a tip with `ParseError.withTip`; `ParseError.exitCode` is 2.
    let error (app: App) (msg: string) : ParseError =
        Custom(msg, None, Help.errorUsage (messagesOf app) app.Command.Name app.Command [])

    /// Like `error`, for a plugin: with the environment (`FLAP_PLUGIN_HOST` and `FLAP_PLUGIN_NAME`, see
    /// `App.plugin`) the usage line says `app foo`, as the parser's own errors do. Without a plugin it is `error`.
    let errorWith (env: string -> string option) (app: App) (msg: string) : ParseError =
        Custom(msg, None, Help.errorUsage (messagesOf app) (programOf env app) app.Command [])

    /// Like `errorWith`, for a subcommand: `path` is the subcommand names from the root (`["remote"; "add"]`). The
    /// usage shows the full path and the inherited global args. An unknown name is a `DefinitionError`.
    let errorAtWith (env: string -> string option) (path: string list) (app: App) (msg: string) : ParseError =
        let m = messagesOf app
        let rec go (p: string) (cmd: Command) (globals: Arg list) (names: string list) =
            let inherited = globals |> List.filter (fun g -> not (cmd.Args |> List.exists (fun a -> a.Id = g.Id)))
            match names with
            | [] -> Custom(msg, None, Help.errorUsage m p cmd inherited)
            | n :: rest ->
                match cmd.Subcommands |> List.tryFind (fun s -> List.contains n (Help.commandNames s)) with
                | Some sub ->
                    go (p + " " + sub.Name) (Help.inheritFrom cmd sub) (if sub.Passthrough then [] else inherited @ (cmd.Args |> List.filter (fun a -> a.Global))) rest
                | None -> DefinitionError("no subcommand '" + n + "' under '" + p + "'")
        go (programOf env app) app.Command [] path

    /// Like `errorAtWith`, ignoring the environment: `error` for a subcommand.
    let errorAt (path: string list) (app: App) (msg: string) : ParseError = errorAtWith (fun _ -> None) path app msg

    /// Validate a program: the command tree (see `Command.check`) and the settings, such as a response file
    /// prefix, `multicall` without subcommands, or two args that read the same environment variable. Returns a
    /// list of problems (empty when OK).
    let check (app: App) : string list =
        let c = app.Command
        let o = app.Options
        // `App.plugin` owns `--flap-describe`.
        let describeClash =
            if o.Plugin.IsSome && (c.Args |> List.filter (fun a -> a.Id = PluginHost.describeFlag || List.contains PluginHost.describeFlag (Arg.longNames a)) |> List.length) > 1 then
                [ c.Name + ": '--" + PluginHost.describeFlag + "' is reserved for App.plugin, which adds it; rename the arg that uses it" ]
            else
                []
        let responseFileErrors =
            match o.ResponseFiles with
            | Some r when r.Prefix = "" || r.Prefix.StartsWith "-" || r.Prefix |> Seq.exists System.Char.IsWhiteSpace ->
                [ c.Name + ": the response file prefix '" + r.Prefix + "' must be non-empty, not start with '-' and have no whitespace" ]
            | Some r when r.MaxDepth < 1 -> [ c.Name + ": the response file depth must be at least 1" ]
            | _ -> []
        let multicallErrors =
            if o.Multicall && c.Subcommands.IsEmpty then
                [ c.Name + ": multicall has no program name to pick a subcommand by; add subcommands" ]
            else
                []
        let envClashes =
            match o.EnvPrefix with
            | None -> []
            | Some prefix ->
                let envNames = EnvPrefix.all (EnvPrefix.resolve prefix c) |> List.map snd
                (envNames |> List.countBy id |> List.filter (fun (_, n) -> n > 1) |> List.map (fun (n, _) -> c.Name + ": more than one arg reads the environment variable " + n))
                @ (if List.contains (Complete.envVarName c) envNames then
                       [ c.Name + ": an arg reads " + Complete.envVarName c + ", which is the shell completion variable; use Arg.noEnv or Arg.env" ]
                   else
                       [])
        describeClash @ responseFileErrors @ multicallErrors @ CommandCheck.tree c @ envClashes

    /// Throw if the definition is invalid (use in tests / at startup, like clap's debug_assert).
    let debugAssert (app: App) : App =
        match check app with
        | [] -> app
        | errs -> failwith (String.concat "; " errs)

    // The text the built-in `completion` subcommand prints, when the parse matched it.
    let private completionText (app: App) (m: Matches) : string option =
        match app.Options.Completion, m.Sub with
        | Some o, Some(name, sm) when name = o.Name ->
            let shell = Matches.tryString "shell" sm |> Option.bind Complete.tryParseShell
            shell
            |> Option.map (fun sh ->
                let text = if Matches.flag "instructions" sm then Completions.installWith o.Name sh app.Command else Completions.generate sh app
                if text.EndsWith "\n" then text else text + "\n")
        | _ -> None

    let private resolveLevel (env: string -> string option) (isTty: bool) (choice: ColourChoice) : Flap.Console.ColourLevel =
        match choice with
        | ColourChoice.Never -> Flap.Console.NoColour
        | ColourChoice.Auto -> Flap.Console.Capability.colourLevel env isTty
        | ColourChoice.Always ->
            match Flap.Console.Capability.colourLevel env true with
            | Flap.Console.NoColour -> Flap.Console.Colour16
            | level -> level

    // the app's own.
    let private chosenTheme (env: string -> string option) (app: App) : Flap.Console.Theme =
        let fromHost () =
            match asPlugin env app with
            | Some o when not o.OwnTheme -> env "FLAP_PLUGIN_THEME" |> Option.bind Flap.Console.Theme.tryFind
            | _ -> None
        app.Look.ThemeEnv
        |> Option.bind env
        |> Option.bind Flap.Console.Theme.tryFind
        |> Option.orElseWith fromHost
        |> Option.defaultValue app.Look.Theme

    // The text of `--flap-describe`, when it was given to a plugin.
    let private describeText (app: App) (m: Matches) : string option =
        match app.Options.Plugin with
        | Some o when Matches.flag PluginHost.describeFlag m -> Some(Docs.pluginEnvelope o.ForHost o.MinHostApi app)
        | _ -> None

    // What a host tells a plugin about how to draw, as environment variables: the host's theme by name when it is a
    // named one (a custom theme cannot be passed), and its colour choice when it overrides the environment
    // (`Command.colour Never` or `Always`; with `Auto` the plugin decides from the same environment and terminal).
    let internal pluginDisplayVars (env: string -> string option) (app: App) : (string * string) list =
        let theme = chosenTheme env app
        let themeVar =
            match Flap.Console.Theme.tryFind theme.Name with
            | Some named when named = theme -> [ "FLAP_PLUGIN_THEME", theme.Name ]
            | _ -> []
        let colourVars =
            match app.Look.Colour with
            | ColourChoice.Never -> [ "NO_COLOR", "1" ]
            | ColourChoice.Always -> [ "CLICOLOR_FORCE", "1" ] @ (if (env "NO_COLOR" |> Option.defaultValue "") <> "" then [ "NO_COLOR", "" ] else [])
            | ColourChoice.Auto -> []
        themeVar @ colourVars

    let private coloursFor (env: string -> string option) (outTty: bool) (errTty: bool) (app: App) : Colours =
        let theme = chosenTheme env app
        let out = resolveLevel env outTty app.Look.Colour
        let err = resolveLevel env errTty app.Look.Colour

        { Out = out <> Flap.Console.NoColour
          Err = err <> Flap.Console.NoColour
          OutTheme = Flap.Console.Theme.downgrade out theme
          ErrTheme = Flap.Console.Theme.downgrade err theme }

    /// Draw an error as the terminal and environment call for: help (and other exit-0 output) in the stdout theme,
    /// errors in the stderr theme, with the command's messages and help renderer. Parsing never does this, so the
    /// colour and theme are decided here, after it.
    let renderErrorWith (env: string -> string option) (outTty: bool) (errTty: bool) (app: App) (e: ParseError) : string =
        let colours = coloursFor env outTty errTty app
        let theme = if ParseError.exitCode e = 0 then colours.OutTheme else colours.ErrTheme
        ParseError.renderUsing app.Look.HelpRenderer { Theme = theme; Width = app.Look.HelpWidth; Messages = messagesOf app } e

    // The shared parse: definition check, parser with config, validators, built-in completion command, and
    // (in `Reject` mode) unknown config keys.
    let private tryParseCore
        (env: string -> string option)
        (config: Config)
        (argv: string list)
        (app: App)
        : Result<Matches, ParseError> =
        let cmd = app.Command
        match check app with
        | [] ->
            let prog = programOf env app
            let parsed =
                Parser.parseCommandWithConfig env config app.Options prog cmd [] argv
                |> Result.bind (fun m ->
                    match describeText app m with
                    | Some text -> Error(DisplayOutput text)
                    | None -> Ok m)
                |> Result.bind (fun m -> Parser.runValidators app.Options prog cmd [] m |> Result.map (fun () -> m))
                |> Result.bind (fun m ->
                    match completionText app m with
                    | Some text -> Error(DisplayOutput text)
                    | None -> Ok m)
            // A typo in a config file is reported before other errors, but never hides help or version.
            match parsed with
            | Error(DisplayHelp _ | DisplayVersion _ | DisplayOutput _) -> parsed
            | _ when app.Options.ConfigUnknown = UnknownConfigKeys.Reject ->
                match Config.unknownKeys cmd config with
                | [] -> parsed
                | (key, origin) :: _ ->
                    let known = Config.knownKeys cmd |> Set.toList
                    let tip =
                        Parser.suggest key known |> Option.map (fun s -> (messagesOf app).TipSimilarKey s)
                    Error(Custom((messagesOf app).ErrUnknownConfigKey key origin, tip, Help.errorUsage (messagesOf app) prog cmd []))
            | _ -> parsed
        | errs -> Error(DefinitionError(String.concat "; " errs))

    /// Expand the `@file` words of `argv` (see `App.responseFiles`), reading each file with `read` (`None`: it
    /// cannot be read). Pure: the file system is only touched by the `read` you pass. A command without
    /// `responseFiles` gets `argv` back unchanged. The first problem is a `ResponseFileError`.
    let expandResponseFiles (read: string -> string option) (argv: string list) (app: App) : Result<string list, ParseError> =
        match app.Options.ResponseFiles with
        | None -> Ok argv
        | Some o ->
            let m = messagesOf app
            let usage () = Help.errorUsage m app.Command.Name app.Command []
            let fail path reason = Error(ResponseFileError(path, reason, usage ()))
            let lines (text: string) =
                text.Split('\n') |> Array.map (fun l -> l.TrimEnd '\r') |> Array.filter (fun l -> l <> "") |> List.ofArray
            // Returns the expanded words and whether a `--` was seen (it ends expansion for everything after it).
            let rec go (stack: string list) (afterDd: bool) (words: string list) : Result<string list * bool, ParseError> =
                match words with
                | [] -> Ok([], afterDd)
                | w :: rest ->
                    if afterDd then
                        go stack true rest |> Result.map (fun (r, d) -> w :: r, d)
                    elif w = "--" then
                        go stack true rest |> Result.map (fun (r, d) -> w :: r, d)
                    elif w.StartsWith(o.Prefix + o.Prefix) then
                        go stack false rest |> Result.map (fun (r, d) -> w.Substring o.Prefix.Length :: r, d)
                    elif w.StartsWith o.Prefix && w.Length > o.Prefix.Length then
                        let path = w.Substring o.Prefix.Length
                        if List.contains path stack then
                            fail path m.WhyIncludesItself
                        elif stack.Length >= o.MaxDepth then
                            fail path (m.WhyTooDeep o.MaxDepth)
                        else
                            match read path with
                            | None -> fail path m.WhyUnreadable
                            | Some text ->
                                match go (path :: stack) false (lines text) with
                                | Error e -> Error e
                                | Ok(inner, innerDd) ->
                                    go stack innerDd rest |> Result.map (fun (r, d) -> inner @ r, d)
                    else
                        go stack false rest |> Result.map (fun (r, d) -> w :: r, d)
            go [] false argv |> Result.map fst

    // The words to parse: `@file` words expanded when the input has a reader (`ParseInput.withResponseFiles`).
    let private expandWords (input: ParseInput) (argv: string list) (app: App) : Result<string list, ParseError> =
        match input.ReadFile with
        | Some read -> expandResponseFiles read argv app
        | None -> Ok argv

    /// Parse without side effects: no console, no process, no terminal. Everything outside `argv` comes from
    /// `input` (see `ParseInput`): the environment for `Arg.env`, config values (command line > env > config >
    /// default; `Matches.valueSource` says `Config origin` for a value that came from config), a reader for
    /// `@file` words, and config files that could not be read (an error, never over help or version). With
    /// `Command.configUnknownKeys Reject`, a config key that matches no arg is an error.
    ///
    /// The result is data, so it holds no colour, theme or width: draw an error with `ParseError.render*` or
    /// `Command.renderErrorWith`.
    let tryParseIn (input: ParseInput) (argv: string list) (app: App) : Result<Matches, ParseError> =
        match expandWords input argv app with
        | Error e -> Error e
        | Ok argv ->
            match tryParseCore input.Env input.Config argv app, input.ConfigProblems with
            | (Error(DisplayHelp _ | DisplayVersion _ | DisplayOutput _ | DefinitionError _) as r), _ -> r
            | _, problem :: _ -> Error(Custom(problem, None, Help.errorUsage (messagesOf app) (programOf input.Env app) app.Command []))
            | r, [] -> r

    /// `tryParseIn` with an environment lookup for `Arg.env` and nothing else.
    let tryParseWith (env: string -> string option) (argv: string list) (app: App) : Result<Matches, ParseError> =
        tryParseIn (ParseInput.defaults |> ParseInput.withEnv env) argv app

    /// `tryParseIn` ignoring environment variables.
    let tryParse (argv: string list) (app: App) : Result<Matches, ParseError> =
        tryParseIn ParseInput.defaults argv app

    /// Like `tryParseIn`, but reports every problem it can find instead of the first: each unknown or invalid
    /// word, and every failed check (missing required args, conflicts, a missing subcommand, ...) of the command
    /// and the subcommands it reached, in the order found. A word that fails is skipped (with the value of an
    /// option whose value was invalid), so one mistake does not cascade into others. Help, version and
    /// completion requests still stop at once and come back as the only error. Validators added with
    /// `Command.validate` run only when nothing else failed. `tryParseIn` and `Command.parse` are unchanged and
    /// report the first error only, like clap; the first error of this list is the one they report, except where
    /// a later help or version request wins.
    let tryParseAllIn (input: ParseInput) (argv: string list) (app: App) : Result<Matches, ParseError list> =
        match expandWords input argv app with
        | Error e -> Error [ e ]
        | Ok argv ->
            match check app with
            | [] ->
                match Parser.parseCommandCollect input.Env input.Config app.Options (programOf input.Env app) app.Command [] argv with
                | Error e -> Error [ e ]
                | Ok(_, (_ :: _ as errors)) -> Error errors
                | Ok(_, []) -> tryParseIn { input with ReadFile = None } argv app |> Result.mapError (fun e -> [ e ])
            | errs -> Error [ DefinitionError(String.concat "; " errs) ]

    /// `tryParseAllIn` ignoring environment variables.
    let tryParseAll (argv: string list) (app: App) : Result<Matches, ParseError list> =
        tryParseAllIn ParseInput.defaults argv app

    // The program name from `argv[0]`: no directory, no `.exe`.
    let private programName (argv0: string) : string =
        let n = argv0.Substring(max (argv0.LastIndexOf '/') (argv0.LastIndexOf '\\') + 1)
        if n.ToLowerInvariant().EndsWith ".exe" then n.Substring(0, n.Length - 4) else n

    /// The app to parse when the program is called `argv0` (see `App.multicall`): the subcommand named by the
    /// program (a name or alias, hidden ones too) becomes the root, as a program of its own, with the root's
    /// globals, version (when it has none), options (messages, response files, config handling), look (theme,
    /// colour, help width and renderer) and environment variable names (`MYAPP_LS_ALL` for `ls --all`). Matches,
    /// help, usage, completions and docs then name it (`ls`), and a handler on it runs. `app` itself when
    /// `multicall` is off or the program name is not a subcommand. Pure.
    let forProgram (argv0: string) (app: App) : App =
        if not app.Options.Multicall then
            app
        else
            let cmd = app.Command
            let name = programName argv0
            match cmd.Subcommands |> List.tryFind (fun s -> List.contains name (Help.commandNames s)) with
            | None -> app
            | Some sub ->
                let sub = Help.inheritFrom cmd sub
                let globals =
                    cmd.Args
                    |> List.filter (fun g -> g.Global && not (sub.Args |> List.exists (fun a -> a.Id = g.Id)))
                let inheritsVersion = sub.VersionText.IsNone && sub.LongVersion.IsNone
                { app with
                    Command =
                        { sub with
                            Args = sub.Args @ globals
                            VersionText = (if inheritsVersion then cmd.VersionText else sub.VersionText)
                            LongVersion = (if inheritsVersion then cmd.LongVersion else sub.LongVersion) }
                    Options =
                        { app.Options with
                            Multicall = false
                            Completion = None
                            Plugin = None
                            HostPlugins = None
                            EnvPrefix = None } }

    /// Best-effort parse that keeps what it could read. Returns the `Matches` built from every word that parsed,
    /// plus the errors `tryParseAllIn` would report (in the order found; none: a normal success, and the matches
    /// are then those of `tryParse`). A word that fails is left out, with the value of an option whose value was
    /// invalid. Help, version and completion requests, and a definition error, are not partial results: they
    /// come back as the only error with empty matches. `Command.validate` validators run only when nothing else
    /// failed, as in `tryParseAll`.
    let tryParsePartialIn (input: ParseInput) (argv: string list) (app: App) : Matches * ParseError list =
        let cmd = app.Command
        match expandWords input argv app with
        | Error e -> Matches.empty cmd.Name, [ e ]
        | Ok argv ->
            match check app with
            | [] ->
                match Parser.parseCommandCollect input.Env input.Config app.Options (programOf input.Env app) cmd [] argv with
                | Error e -> Matches.empty cmd.Name, [ e ]
                | Ok(m, (_ :: _ as errors)) -> m, errors
                | Ok(m, []) ->
                    match tryParseIn { input with ReadFile = None } argv app with
                    | Ok m2 -> m2, []
                    | Error e -> m, [ e ]
            | errs -> Matches.empty cmd.Name, [ DefinitionError(String.concat "; " errs) ]

    /// `tryParsePartialIn` ignoring environment variables.
    let tryParsePartial (argv: string list) (app: App) : Matches * ParseError list =
        tryParsePartialIn ParseInput.defaults argv app

    /// The edge of parsing: answers completion requests, then parses with `tryParseIn` and prints what is not
    /// a successful parse. `Ok matches` after printing any deprecation warnings to `io.Err` (and, with
    /// `UnknownConfigKeys.Warn`, a warning per unknown config key). `Error code`: something was printed (help,
    /// version, output, an error or completion candidates) and the program should end with `code` (0 or 2);
    /// nothing here exits the process. Help and other exit-0 text goes to `io.Out`, errors to `io.Err`, each drawn
    /// in the theme of its stream (see `renderErrorWith`). The environment is `io.Env` (`input.Env` is ignored here).
    let parseIn (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : Result<Matches, int> =
        let input = { input with Env = io.Env }
        // Completion mode: a generated script calls the program with `<NAME>_COMPLETE=<shell>`
        // and the words typed so far. Print candidates and stop instead of parsing.
        match Complete.respond io.Env argv app with
        | Some text ->
            io.Out text
            Error 0
        | None ->
        match tryParseIn input argv app with
        | Ok m ->
            // Deprecations go to stderr only, so nothing the program prints to stdout is changed.
            let theme = (coloursFor io.Env io.OutTty io.ErrTty app).ErrTheme
            m.Warnings |> List.iter (fun w -> io.Err(Warning.renderMessages (messagesOf app) theme w + "\n"))
            if app.Options.ConfigUnknown = UnknownConfigKeys.Warn then
                Config.unknownKeys app.Command input.Config
                |> List.iter (fun (key, origin) -> io.Err((messagesOf app).LabelWarning + " " + (messagesOf app).ErrUnknownConfigKey key origin + "\n"))
            Ok m
        | Error e ->
            let rendered = renderErrorWith io.Env io.OutTty io.ErrTty app e
            let text = if rendered.EndsWith "\n" then rendered else rendered + "\n"
            if ParseError.exitCode e = 0 then io.Out text else io.Err text
            Error(ParseError.exitCode e)

    /// The path of the config file the end user named: the value of the arg `explicitArg` (`--config FILE`, see
    /// `Arg.configFile`; its id is `ConfigSearch.ExplicitArg`), found with a lenient parse of the command line and
    /// the environment, so `--config FILE` and `MYAPP_CONFIG` both work. Pure.
    let explicitConfigPath (env: string -> string option) (explicitArg: string option) (argv: string list) (app: App) : string option =
        explicitArg
        |> Option.bind (fun id ->
            let rec chain (m: Matches) = m :: (match m.Sub with Some(_, s) -> chain s | None -> [])
            chain (Parser.parseLenient env app.Options app.Command argv)
            |> List.rev
            |> List.tryPick (fun m -> Map.tryFind id m.Values |> Option.bind List.tryLast))

    // ---- Handlers and dispatch: an optional layer on top of parsing ----

    // Follow `Sub` down the definition: the deepest command matched, the matches on the way (deepest first) and,
    // when the name is not a declared subcommand, the external subcommand taken by `allowExternalSubcommands`.
    let private resolve (root: Command) (m: Matches) : Invocation =
        let rec walk (cmd: Command) (m: Matches) (chain: Matches list) (path: string list) (wraps: Middleware list) =
            match m.Sub with
            | None -> cmd, m, chain, path, None, wraps @ cmd.Middleware
            | Some(name, sm) ->
                let persistent = wraps @ (cmd.Middleware |> List.filter (fun w -> w.Persistent))
                match cmd.Subcommands |> List.tryFind (fun s -> List.contains name (Help.commandNames s)) with
                | Some sub when sub.Passthrough ->
                    // The words after a passthrough's name are the external args; its own handler still runs.
                    let sub = Help.inheritFrom cmd sub
                    sub, sm, sm :: chain, path @ [ sub.Name ], Some(sub.Name, Matches.externalArgs sm), persistent @ sub.Middleware
                | Some sub -> walk (Help.inheritFrom cmd sub) sm (sm :: chain) (path @ [ sub.Name ]) persistent
                | None -> cmd, m, chain, path, Some(name, Matches.externalArgs sm), wraps @ cmd.Middleware
        let cmd, leaf, chain, path, ext, wraps = walk root m [ m ] [] []
        let ctx: Context =
            { Leaf = leaf
              Chain = chain
              Path = path
              Command = cmd
              External = ext
              Cancel = CancellationToken.None
              Out = ignore
              Err = ignore }
        { Context = ctx; Handler = cmd.Handler; Middleware = wraps }

    /// Parse like `tryParseIn` and pick the handler of the deepest matched command, without running
    /// anything. Pure: test dispatch by looking at `Context.Path`, `Context.External` and the values.
    let tryRunIn (input: ParseInput) (argv: string list) (app: App) : Result<Invocation, ParseError> =
        tryParseIn input argv app |> Result.map (resolve app.Command)

    /// `tryRunIn` ignoring the environment.
    let tryRun (argv: string list) (app: App) : Result<Invocation, ParseError> =
        tryRunIn ParseInput.defaults argv app

    // What the run writes to stderr is drawn with: the error theme at the stream's colour level, and the messages.
    type private Rendering = { LookTheme: Flap.Console.Theme; LookMessages: Messages }

    let private handlerErrorText (look: Rendering) (e: HandlerError) : string =
        let theme = look.LookTheme
        let err =
            Flap.Console.Style.render
                (if theme.Failure = Flap.Console.Style.empty then Flap.Console.Style.empty else Flap.Console.Style.bold theme.Failure)
                look.LookMessages.LabelError
        let tip = Flap.Console.Style.render theme.Tip look.LookMessages.LabelTip
        err + " " + e.Message + (match e.Tip with Some t -> "\n\n  " + tip + " " + t | None -> "") + "\n"

    // Parse and pick the handler. `Error code`: help, version, a parse error or a completion request was printed
    // and the run is over.
    let private prepare (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : Result<Context * Handler option * Middleware list * Rendering, int> =
        match parseIn io input argv app with
        | Error code -> Error code
        | Ok m ->
            let inv = resolve app.Command m
            let ctx = { inv.Context with Out = io.Out; Err = io.Err }
            Ok(ctx, inv.Handler, inv.Middleware, { LookTheme = (coloursFor io.Env io.OutTty io.ErrTty app).ErrTheme; LookMessages = messagesOf app })

    let private definitionError (io: RunIo) (theme: Rendering) (message: string) : int =
        io.Err(ParseError.renderMessages theme.LookMessages theme.LookTheme (DefinitionError message) + "\n")
        ParseError.exitCode (DefinitionError message)

    // The commands without a handler: a group shows its help, anything else is a definition error.
    let private noHandler (io: RunIo) (theme: Rendering) (app: App) (ctx: Context) : int =
        let name = String.concat " " (programOf io.Env app :: ctx.Path)
        match ctx.External with
        | Some(ext, _) -> definitionError io theme ("no handler for external subcommand '" + ext + "' of '" + name + "'")
        | None when ctx.Command.Subcommands.IsEmpty -> definitionError io theme ("no handler for '" + name + "'")
        | None ->
            // A group without a handler of its own shows its help, like `app group --help`.
            match tryParseIn (ParseInput.defaults |> ParseInput.withEnv io.Env) (ctx.Path @ [ "--help" ]) app with
            | Error(DisplayHelp _ as help) ->
                let text = renderErrorWith io.Env io.OutTty io.ErrTty app help
                io.Out(if text.EndsWith "\n" then text else text + "\n")
                0
            | _ -> definitionError io theme ("no handler for '" + name + "'")

    let private finish (io: RunIo) (theme: Rendering) (r: Result<int, HandlerError>) : int =
        match r with
        | Ok code -> code
        | Error e ->
            io.Err(handlerErrorText theme e)
            e.Code

    let private fromException (io: RunIo) (theme: Rendering) (ex: exn) : int =
        io.Err(handlerErrorText theme (HandlerError.fail ex.Message))
        1

    // The conventional exit code of a process that ended on SIGINT.
    [<Literal>]
    let private InterruptedCode = 130

    // Whether the handler and everything around it return exit codes directly (no Task anywhere).
    let private isSyncPipeline (handler: Handler) (wraps: Middleware list) : bool =
        (match handler with
         | SyncHandler _ -> true
         | TaskHandler _ -> false)
        && wraps |> List.forall (fun w ->
            match w.Kind with
            | TaskMiddleware _ -> false
            | _ -> true)

    // The handler wrapped in its middleware, outermost first, as one function. A hook's `Error` is printed here,
    // where the theme and the writers are known.
    let private syncPipeline
        (io: RunIo)
        (theme: Rendering)
        (h: Context -> Result<int, HandlerError>)
        (wraps: Middleware list)
        : Context -> int =
        let inner (ctx: Context) = finish io theme (h ctx)
        let wrap (w: Middleware) (next: Context -> int) : Context -> int =
            match w.Kind with
            | SyncMiddleware f -> fun ctx -> f ctx next
            | Hooks(b, a) ->
                fun ctx ->
                    match (match b with Some b -> b ctx | None -> Ok()) with
                    | Error e -> finish io theme (Error e)
                    | Ok() ->
                        let code = next ctx
                        match a with
                        | Some a -> a ctx code
                        | None -> code
            | TaskMiddleware _ -> failwith "a Task middleware needs the Task pipeline"
        List.foldBack wrap wraps inner

    let private taskPipeline
        (io: RunIo)
        (theme: Rendering)
        (h: Handler)
        (wraps: Middleware list)
        : Context -> Task<int> =
        let inner (ctx: Context) : Task<int> =
            match h with
            | SyncHandler f -> Task.FromResult(finish io theme (f ctx))
            | TaskHandler f ->
                task {
                    let! r = f ctx
                    return finish io theme r
                }
        let wrap (w: Middleware) (next: Context -> Task<int>) : Context -> Task<int> =
            match w.Kind with
            | TaskMiddleware f -> fun ctx -> f ctx next
            | Hooks(b, a) ->
                fun ctx ->
                    task {
                        match (match b with Some b -> b ctx | None -> Ok()) with
                        | Error e -> return finish io theme (Error e)
                        | Ok() ->
                            let! code = next ctx
                            match a with
                            | Some a -> return a ctx code
                            | None -> return code
                    }
            | SyncMiddleware f ->
                fun ctx ->
                    task {
#if FABLE_COMPILER
                        return failwith "a sync middleware cannot wrap a Task or Async handler under Fable: use middlewareTask, middlewareAsync, before or after"
#else
                        return f ctx (fun c -> (next c).GetAwaiter().GetResult())
#endif
                    }
        List.foldBack wrap wraps inner

    // Run a task pipeline. Ctrl+C: the first press cancels `ctx.Cancel`, the second leaves at once (code 130). A
    // task that ends cancelled is code 130 and prints nothing. The source is not disposed: it has no timer or wait
    // handle, so there is nothing to release (and it keeps this Fable-compatible).
    let private execTask (io: RunIo) (theme: Rendering) (ctx: Context) (run: Context -> Task<int>) : Task<int> =
        task {
            let cts = new CancellationTokenSource()
            let presses = ref 0
            let unsubscribe =
                io.OnInterrupt(fun () ->
                    presses.Value <- presses.Value + 1
                    if presses.Value = 1 then cts.Cancel() else io.Exit InterruptedCode)
            try
                try
                    return! run { ctx with Cancel = cts.Token }
                with
                | :? OperationCanceledException -> return InterruptedCode
                | ex -> return fromException io theme ex
            finally
                unsubscribe ()
        }

    /// Like `runIn`, returning a `Task` so a `Task` or `Async` handler is awaited instead of blocked on. While
    /// such a handler (or `Task` middleware) runs, `io.OnInterrupt` is subscribed: the first Ctrl+C cancels
    /// `Context.Cancel`, the second calls `io.Exit 130`; a handler that ends with `OperationCanceledException`
    /// gives exit code 130.
    let runTaskIn (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : Task<int> =
        match prepare io input argv app with
        | Error code -> Task.FromResult code
        | Ok(ctx, handler, wraps, theme) ->
            match handler with
            | None -> Task.FromResult(noHandler io theme app ctx)
            | Some(SyncHandler f as h) when isSyncPipeline h wraps ->
                Task.FromResult(
                    try
                        syncPipeline io theme f wraps ctx
                    with ex ->
                        fromException io theme ex
                )
            | Some h -> execTask io theme ctx (taskPipeline io theme h wraps)

    /// `runTaskIn` as an `Async`.
    let runAsyncIn (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : Async<int> =
        async { return! runTaskIn io input argv app |> Async.AwaitTask }

    /// `runTaskIn` with no config, response files or config problems (`ParseInput.defaults`).
    let runTaskWith (io: RunIo) (argv: string list) (app: App) : Task<int> = runTaskIn io ParseInput.defaults argv app

    /// `runAsyncIn` with `ParseInput.defaults`.
    let runAsyncWith (io: RunIo) (argv: string list) (app: App) : Async<int> = runAsyncIn io ParseInput.defaults argv app

    /// Parse and run the handler of the deepest matched command, with its I/O in `io`; returns the exit code.
    /// - help, version, completion and parse errors are printed as `Command.parse` does (code 0 or 2);
    /// - a command with subcommands but no handler prints its help to stdout (code 0);
    /// - a command with neither is an error (code 2), as is an external subcommand nobody handles;
    /// - a handler's `Error` prints `error:` to stderr and returns its code; an exception prints `error:` and returns 1;
    /// - a `Task` or `Async` handler is waited for on .NET (Ctrl+C cancels it, see `runTaskWith`); under Fable that
    ///   is a definition error, use `runTaskWith` or `runAsyncWith`.
    /// The input (`ParseInput`) adds config values, a reader for `@file` words and config problems; the environment is
    /// `io.Env`. Never exits the process; `Command.run` is this with the process's I/O.
    let runIn (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : int =
        match prepare io input argv app with
        | Error code -> code
        | Ok(ctx, handler, wraps, theme) ->
            match handler with
            | None -> noHandler io theme app ctx
            | Some(SyncHandler f as h) when isSyncPipeline h wraps ->
                try
                    syncPipeline io theme f wraps ctx
                with ex ->
                    fromException io theme ex
            | Some h ->
#if FABLE_COMPILER
                definitionError io theme ("'" + String.concat " " (programOf io.Env app :: ctx.Path) + "' has a Task or Async handler or middleware: use Command.runTaskWith or runAsyncWith")
#else
                (execTask io theme ctx (taskPipeline io theme h wraps)).GetAwaiter().GetResult()
#endif

    /// `runIn` with no config, response files or config problems (`ParseInput.defaults`).
    let runWith (io: RunIo) (argv: string list) (app: App) : int = runIn io ParseInput.defaults argv app

    // The words to parse for a program that runs plugins: `@file` words expanded with `read` (see `responseFiles`)
    // before the host decides which plugin to run, unless a completion request is being answered (its words are not
    // files). `Error text` is the rendered message to print.
    let internal expandEdge (read: string -> string option) (io: RunIo) (argv: string list) (app: App) : Result<string list, string> =
        if app.Options.ResponseFiles.IsNone || (Complete.respond io.Env argv app).IsSome then
            Ok argv
        else
            match expandResponseFiles read argv app with
            | Ok a -> Ok a
            | Error e ->
                let text = renderErrorWith io.Env io.OutTty io.ErrTty app e
                Error(if text.EndsWith "\n" then text else text + "\n")

#if !FABLE_COMPILER
    // The real files for response files: `None` when a file is missing or cannot be read.
    let private readFile (path: string) : string option =
        try
            if System.IO.File.Exists path then Some(System.IO.File.ReadAllText path) else None
        with _ ->
            None

    // The process's environment and terminals; help is wrapped to the terminal when stdout is one.
    // The program name the process was started as (`argv[0]`), for `Command.multicall`.
    let private argv0 () : string =
        match System.Environment.GetCommandLineArgs() with
        | [||] -> ""
        | a -> a.[0]

    let internal edge (app: App) =
        let app = forProgram (argv0 ()) app
        let env (name: string) : string option =
            match System.Environment.GetEnvironmentVariable name with
            | null -> None
            | v -> Some v
        let outTty = Flap.Console.Terminal.isOutputTty ()
        let app =
            match app.Look.HelpWidth with
            | None when outTty -> { app with Look = { app.Look with HelpWidth = Some(min 100 ((Flap.Console.Terminal.system ()).Width())) } }
            | _ -> app
        env, outTty, Flap.Console.Terminal.isErrorTty (), app

    // The process's I/O for `run`: Ctrl+C is `Console.CancelKeyPress` (cancelled, so the process is not killed).
    let internal processIo (env: string -> string option) (outTty: bool) (errTty: bool) : RunIo =
        { Env = env
          Out = fun s -> System.Console.Out.Write s
          Err = fun s -> System.Console.Error.Write s
          OutTty = outTty
          ErrTty = errTty
          OnInterrupt =
            fun f ->
                let h = ConsoleCancelEventHandler(fun _ e ->
                    e.Cancel <- true
                    f ())
                System.Console.CancelKeyPress.AddHandler h
                fun () -> System.Console.CancelKeyPress.RemoveHandler h
          Exit = fun code -> exit code }

    // The input of the real process: `@file` words are real files.
    let private processInput : ParseInput = ParseInput.defaults |> ParseInput.withResponseFiles readFile

    /// Parse real process arguments with config files: reads the layers of `search` (a missing file is skipped),
    /// then the file named by the explicit arg (`--config FILE`, see `Arg.configFile`; it must exist), merges
    /// them (the explicit file wins) and parses with `tryParseIn`'s precedence: command line > env > config >
    /// default. A file that cannot be read or parsed is an error (exit 2) that names it and the line;
    /// help and version still work. `Command.configUnknownKeys Warn` prints unknown keys to stderr. .NET only.
    /// To do the same with your own files, build a `ParseInput` (`withConfig`, `withConfigProblems`) and call `parseIn`.
    let parseWithConfigFiles (search: ConfigSearch) (argv: string list) (app: App) : Matches =
        let env, outTty, errTty, app = edge app
        let config, problems = ConfigSearch.load (explicitConfigPath env search.ExplicitArg argv app) search
        let input =
            processInput
            |> ParseInput.withConfig config
            |> ParseInput.withConfigProblems (problems |> List.map ConfigError.render)
        match parseIn (processIo env outTty errTty) input argv app with
        | Ok m -> m
        | Error code -> exit code

    /// Parse real process arguments: prints help/version/errors and exits like clap. `@file` words are expanded
    /// when the command uses `Command.responseFiles`. Not available under Fable; use `parseIn` or `tryParse` there.
    let parse (argv: string list) (app: App) : Matches =
        let env, outTty, errTty, app = edge app
        match parseIn (processIo env outTty errTty) processInput argv app with
        | Ok m -> m
        | Error code -> exit code

    /// Parse the real process arguments, run the handler of the deepest matched command and return its exit code
    /// (return it from `main`; nothing here calls `exit`). Help, version and errors are printed as `parse` does.
    /// Not available under Fable; use `runWith` there.
    let run (argv: string list) (app: App) : int =
        let env, outTty, errTty, app = edge app
        runIn (processIo env outTty errTty) processInput argv app

    /// Like `run`, returning a `Task` (see `runTaskIn`): Ctrl+C cancels the handler's token once, and exits with
    /// code 130 the second time. .NET only.
    let runTask (argv: string list) (app: App) : Task<int> =
        let env, outTty, errTty, app = edge app
        runTaskIn (processIo env outTty errTty) processInput argv app

    /// Like `runTask`, as an `Async`.
    let runAsync (argv: string list) (app: App) : Async<int> =
        async { return! runTask argv app |> Async.AwaitTask }
#endif
