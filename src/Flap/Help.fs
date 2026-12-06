namespace Flap

open Flap.Console

module Help =

    // The theme to draw help in. It is already converted to the terminal's colour level; `Theme.plain` styles
    // nothing, so plain output is unchanged.
    let private ofColour (colour: bool) : Theme =
        if colour then Theme.defaultTheme else Theme.plain

    let private heading (theme: Theme) (text: string) = Style.render theme.Header text

    let private nameStyle (theme: Theme) (text: string) = Style.render theme.Literal text

    let private placeholder (theme: Theme) (text: string) = Style.render theme.Placeholder text

    let private plainOf (segs: LabelPart list) : string = LabelPart.plain segs

    let private styledOf (theme: Theme) (segs: LabelPart list) : string =
        segs
        |> List.map (fun s ->
            match s with
            | LabelPart.Text t -> t
            | LabelPart.Name t -> nameStyle theme t
            | LabelPart.Value t -> placeholder theme t)
        |> String.concat ""

    /// The messages of a command: its own, or the English ones.
    let internal messagesOf (cmd: Command) : Messages = defaultArg cmd.Messages Messages.english

    let private builtinHelp (m: Messages) (long: bool) : Arg =
        { Arg.create "help" with
            Short = Some 'h'
            Long = Some "help"
            Action = Help
            MinValues = 0
            MaxValues = 0
            HelpText = Some(if long then m.HelpLong else m.HelpShort) }

    let private builtinVersion (m: Messages) : Arg =
        { Arg.create "version" with
            Short = Some 'V'
            Long = Some "version"
            Action = Version
            MinValues = 0
            MaxValues = 0
            HelpText = Some m.HelpVersion }

    /// Whether the command has the built-in `-V` / `--version` flag: it has a version and the flag is not disabled.
    let hasVersion (cmd: Command) : bool =
        cmd.VersionFlag && (cmd.VersionText.IsSome || cmd.LongVersion.IsSome)

    /// Built-in help/version flags for a command.
    let builtins (cmd: Command) : Arg list =
        let m = messagesOf cmd
        (if cmd.HelpFlag then [ builtinHelp m false ] else [])
        @ (if hasVersion cmd then [ builtinVersion m ] else [])

    /// Text up to the first blank line.
    let private firstParagraph (t: string) : string =
        let t = t.Replace("\r\n", "\n").Trim()
        match t.IndexOf "\n\n" with
        | -1 -> t
        | i -> t.Substring(0, i).Trim()

    /// The paragraphs of a text, split at blank lines.
    let internal paragraphs (t: string) : string list =
        let rec go (rest: string) =
            match rest.IndexOf "\n\n" with
            | -1 -> [ rest ]
            | i -> rest.Substring(0, i) :: go (rest.Substring(i + 2))
        go (t.Replace("\r\n", "\n")) |> List.map (fun p -> p.Trim('\n', ' ')) |> List.filter (fun p -> p <> "")

    /// What `-h` and shell completions show for an arg: its `help`, or the first paragraph of its `longHelp`.
    let shortText (a: Arg) : string option =
        match a.HelpText, a.LongHelp with
        | Some _ as h, _ -> h
        | None, Some l -> Some(firstParagraph l)
        | None, None -> None

    /// What `--help` shows for an arg: its `longHelp`, or its `help`.
    let longText (a: Arg) : string option =
        match a.LongHelp with
        | Some _ as l -> l
        | None -> a.HelpText

    let valueNameOf (a: Arg) =
        match a.ValueName with
        | Some n -> n
        | None -> a.Id.ToUpperInvariant()

    /// Every name the parser accepts for a subcommand: its name, then the visible and hidden aliases.
    let commandNames (c: Command) : string list = c.Name :: c.CommandAliases @ c.HiddenCommandAliases

    /// Display name of an arg in messages, e.g. `--name <NAME>` or `<FILE>`.
    let argDisplay (a: Arg) : string =
        match a.Index, a.Long, a.Short with
        | Some _, _, _ -> "<" + valueNameOf a + ">"
        | None, Some l, _ -> "--" + l
        | None, None, Some s -> "-" + string s
        | _ -> a.Id

    let internal argSegs (a: Arg) : LabelPart list =
        match a.Index with
        | Some _ -> [ LabelPart.Value("<" + valueNameOf a + (if a.MaxValues > 1 then ">..." else ">")) ]
        | None ->
            // Long aliases follow the primary long name, like subcommand aliases: `-c, --colour, --color`.
            // A negatable flag shows both spellings at once: `--[no-]color`.
            let longName (l: string) = LabelPart.Name((if a.Negatable then "--[no-]" else "--") + l)
            let aliasSegs =
                match a.Long with
                | Some _ -> a.Aliases |> List.collect (fun al -> [ LabelPart.Text ", "; longName al ])
                | None -> []
            // Visible short aliases follow the short name: `-c, -k, --colour`.
            let shorts =
                (Option.toList a.Short @ a.VisibleShortAliases)
                |> List.map (fun s -> LabelPart.Name("-" + string s))
                |> List.mapi (fun i p -> if i = 0 then [ p ] else [ LabelPart.Text ", "; p ])
                |> List.concat
            let names =
                match shorts, a.Long with
                | [], Some l -> [ LabelPart.Text "    "; longName l ] @ aliasSegs
                | [], None -> [ LabelPart.Name a.Id ]
                | ss, Some l -> ss @ [ LabelPart.Text ", "; longName l ] @ aliasSegs
                | ss, None -> ss
            // `--opt <V>`, `--opt=<V>` (requireEquals), `--opt [<V>]` / `--opt[=<V>]` (optional value).
            let valueSegs =
                let v = "<" + valueNameOf a + ">"
                match a.DefaultMissing, a.RequireEquals with
                | Some _, true -> [ LabelPart.Text "[="; LabelPart.Value v; LabelPart.Text "]" ]
                | Some _, false -> [ LabelPart.Text " ["; LabelPart.Value v; LabelPart.Text "]" ]
                | None, true -> [ LabelPart.Text "="; LabelPart.Value v ]
                | None, false -> [ LabelPart.Text " "; LabelPart.Value v ]
            if Arg.takesValue a then names @ valueSegs else names

    /// `sub` with the settings it takes from its parent `parent`: the help width and help renderer (only the
    /// root command's are used) and, with `Command.propagateVersion`, the version of a subcommand that has none.
    let inheritWidth (parent: Command) (sub: Command) : Command =
        let propagate = parent.PropagateVersion && parent.VersionFlag && sub.VersionText.IsNone && sub.LongVersion.IsNone
        { sub with
            HelpWidth = parent.HelpWidth
            HelpRenderer = parent.HelpRenderer
            Messages = (match parent.Messages with Some _ -> parent.Messages | None -> sub.Messages)
            PropagateVersion = parent.PropagateVersion || sub.PropagateVersion
            SortHelp = parent.SortHelp || sub.SortHelp
            ShowConfigKeys = parent.ShowConfigKeys || sub.ShowConfigKeys
            WindowsHelp = parent.WindowsHelp || sub.WindowsHelp
            VersionText = if propagate then parent.VersionText else sub.VersionText
            LongVersion = if propagate then parent.LongVersion else sub.LongVersion }

    /// Wrap a block of text to the command's help width; unchanged when there is none.
    let private wrapBlock (cmd: Command) (text: string) : string list =
        match cmd.HelpWidth with
        | Some w -> Width.wrap w text
        | None -> [ text ]

    /// How a required option is written in the usage line: `--name <NAME>`, `-n <NAME>` (no long name),
    /// `--name=<NAME>` (requireEquals), `--name <NAME>...` (repeatable).
    let private usageOption (a: Arg) : string =
        let name =
            match a.Long, a.Short with
            | Some l, _ -> "--" + l
            | None, Some s -> "-" + string s
            | None, None -> a.Id
        if not (Arg.takesValue a) then
            name
        else
            let v = "<" + valueNameOf a + ">"
            match a.DefaultMissing, a.RequireEquals with
            | Some _, true -> name + "[=" + v + "]"
            | Some _, false -> name + " [" + v + "]"
            | None, eq ->
                name + (if eq then "=" else " ") + v + (if a.Action = Append || a.MaxValues > 1 then "..." else "")

    /// The usage line as data: `app --name <NAME> [OPTIONS] <ARG> [COMMAND]`. Required options
    /// (and required groups of options, as `<--a|--b>`) are listed by name, including the required global args
    /// in `globals` (the ones the command inherits); `[OPTIONS]` stands for the rest and is left out when there
    /// are none.
    let usageOf (path: string) (cmd: Command) (globals: Arg list) : HelpUsage =
        let inherited = globals |> List.filter (fun g -> not (cmd.Args |> List.exists (fun a -> a.Id = g.Id)))
        let args = cmd.Args @ inherited
        // An arg that is required unless another is given is not always required, so it is not spelled out.
        let required = args |> List.filter (fun a -> a.Index.IsNone && a.Required && a.RequiredUnless.IsEmpty)
        let requiredIds = required |> List.map (fun a -> a.Id)
        // A required group is spelled out when all its members are options and none is required by itself.
        let groups =
            ArgGroup.all cmd
            |> List.filter (fun g -> g.GroupRequired)
            |> List.choose (fun g ->
                let members = g.Members |> List.choose (fun id -> cmd.Args |> List.tryFind (fun a -> a.Id = id))
                if members.IsEmpty
                   || members.Length <> g.Members.Length
                   || members |> List.exists (fun a -> a.Index.IsSome || List.contains a.Id requiredIds) then
                    None
                else
                    Some(g, members))
        let listed = requiredIds @ (groups |> List.collect (fun (_, ms) -> ms |> List.map (fun a -> a.Id)))
        let hasOpts =
            (builtins cmd @ args)
            |> List.exists (fun a -> a.Index.IsNone && not (Arg.hiddenEverywhere a) && not (List.contains a.Id listed))
        let positionals =
            cmd.Args
            |> List.filter (fun a -> a.Index.IsSome)
            |> List.sortBy (fun a -> a.Index.Value)
            |> List.map (fun a ->
                let n = "<" + valueNameOf a + (if a.MaxValues > 1 then ">..." else ">")
                if a.Required then n else "[" + n.TrimEnd('.') + "]" + (if a.MaxValues > 1 then "..." else ""))
        let sub =
            let m = messagesOf cmd
            if cmd.Subcommands.IsEmpty then []
            elif cmd.SubcommandRequired then [ "<" + m.PlaceholderCommand + ">" ]
            else [ "[" + m.PlaceholderCommand + "]" ]
        let groupParts =
            groups
            |> List.map (fun (g, ms) ->
                "<" + (ms |> List.map usageOption |> String.concat "|") + ">" + (if g.Multiple then "..." else ""))
        { Command = path
          Parts =
            List.map usageOption required @ groupParts
            @ (if hasOpts then [ "[" + (messagesOf cmd).PlaceholderOptions + "]" ] else [])
            @ positionals @ sub }

    /// `Usage: app ...` drawn in `theme`, wrapped to `width` with continuation lines aligned after `Usage: `.
    let renderUsage (m: Messages) (theme: Theme) (width: int option) (u: HelpUsage) : string =
        let parts = nameStyle theme u.Command :: (u.Parts |> List.map (placeholder theme))
        let label = m.HeadingUsage + m.HeadingColon
        let line = heading theme label + " " + String.concat " " parts
        match width with
        | Some w -> Width.wrapIndented "" (String.replicate (Width.display label + 1) " ") w line |> String.concat "\n"
        | None -> line

    /// `Usage: app --name <NAME> [OPTIONS] <ARG> [COMMAND]`, drawn in `theme`. See `usageOf`. Wrapped to the
    /// command's help width.
    let usageWithGlobalsThemed (theme: Theme) (path: string) (cmd: Command) (globals: Arg list) : string =
        renderUsage (messagesOf cmd) theme cmd.HelpWidth (usageOf path cmd globals)

    /// `Usage: app --name <NAME> [OPTIONS] <ARG> [COMMAND]`, in the default theme when `colour` is true. See
    /// `usageWithGlobalsThemed`.
    let usageWithGlobals (colour: bool) (path: string) (cmd: Command) (globals: Arg list) : string =
        usageWithGlobalsThemed (ofColour colour) path cmd globals

    /// `Usage: app [OPTIONS] <ARG> [COMMAND]`, drawn in `theme`. See `usageWithGlobalsThemed`.
    let usageThemed (theme: Theme) (path: string) (cmd: Command) : string = usageWithGlobalsThemed theme path cmd []

    /// `Usage: app [OPTIONS] <ARG> [COMMAND]`, in the default theme when `colour` is true. See `usageWithGlobals`.
    let usageWith (colour: bool) (path: string) (cmd: Command) : string = usageThemed (ofColour colour) path cmd

    /// `Usage: app [OPTIONS] <ARG> [COMMAND]`
    let usage (path: string) (cmd: Command) : string = usageWith false path cmd

    /// The narrowest description column worth wrapping into; below it descriptions go on the next line.
    let private minHelpColumn = 20
    /// The indent of a description placed on the line below its label.
    let private nextLineIndent = String.replicate 10 " "

    /// Rows are (plain label, styled label, help). Columns are aligned on the plain label so
    /// escape codes never affect the padding. With a width, descriptions wrap under their column, or move
    /// below the label when the column would be too narrow.
    let private table (width: int option) (rows: (string * string * string) list) : string list =
        let w = if rows.IsEmpty then 0 else rows |> List.map (fun (l, _, _) -> Width.display l) |> List.max
        let label (l: string) (styled: string) = "  " + styled + String.replicate (w - Width.display l) " " + "  "
        match width with
        | None ->
            rows
            |> List.map (fun (l, styled, h) -> if h = "" then "  " + styled else label l styled + h)
        | Some total when total - (w + 4) >= minHelpColumn ->
            let hang = String.replicate (w + 4) " "
            rows
            |> List.collect (fun (l, styled, h) ->
                if h = "" then [ "  " + styled ] else Width.wrapIndented (label l styled) hang total h)
        | Some total ->
            rows
            |> List.collect (fun (_, styled, h) ->
                ("  " + styled)
                :: (if h = "" then [] else Width.wrapIndented nextLineIndent nextLineIndent total h))

    /// Blocks of lines with a blank line between them.
    let private joinBlank (blocks: string list list) : string list =
        if blocks.IsEmpty then [] else blocks |> List.reduce (fun a b -> a @ [ "" ] @ b)

    /// Whether `--help` lists the possible values one per line, because at least one has a description.
    let private hasValueHelp (a: HelpArg) : bool =
        a.PossibleValues |> List.exists (fun pv -> pv.Help.IsSome)

    /// The `[default: ..]`-style notes. With `--help` (`long`), possible values that have descriptions are
    /// not noted here: they get a `Possible values:` list of their own (see `valueList`).
    // A possible value's name, marked when it is deprecated.
    let private valueName (m: Messages) (pv: PossibleValue) : string =
        if pv.Deprecated.IsSome then m.NoteDeprecatedValue pv.Name else pv.Name

    let private extras (m: Messages) (long: bool) (a: HelpArg) : string list =
        (match a.Default with
         | Some d -> [ m.NoteDefault d ]
         | None -> [])
        @ (match a.DefaultMissing with
           | Some d -> [ m.NoteDefaultMissing d ]
           | None -> [])
        @ (match a.Env with
           | Some e -> [ m.NoteEnv e ]
           | None -> [])
        @ (match a.Config with
           | Some k -> [ m.NoteConfig k ]
           | None -> [])
        @ (match a.PossibleValues with
           | [] -> []
           | _ when long && hasValueHelp a -> []
           | vs -> [ m.NotePossibleValues(vs |> List.map (valueName m)) ])
        @ (match a.Arg.Deprecated with
           | Some _ -> [ m.NoteDeprecated ]
           | None -> [])

    /// The `Possible values:` list of the long layout: a `- name: description` line per visible value, wrapped
    /// with the description hanging under the name. Empty unless a value has a description.
    let private valueList (m: Messages) (width: int option) (a: HelpArg) : string list =
        if not (hasValueHelp a) then
            []
        else
            let flat (h: string) = h.Replace("\r", "").Replace("\n", " ").Trim()
            let entry (pv: PossibleValue) =
                let text =
                    match pv.Help with
                    | Some h when flat h <> "" -> valueName m pv + ": " + flat h
                    | _ -> valueName m pv
                match width with
                | Some w -> Width.wrapIndented (nextLineIndent + "- ") (nextLineIndent + "  ") w text
                | None -> [ nextLineIndent + "- " + text ]
            (nextLineIndent + m.HeadingPossibleValues + m.HeadingColon) :: (a.PossibleValues |> List.collect entry)

    let private annotate (m: Messages) (a: HelpArg) (long: bool) : string =
        let h = String.concat "\n\n" a.Paragraphs
        String.concat " " (List.filter (fun s -> s <> "") (h :: extras m long a))

    /// The long layout: each entry is the label, then its paragraphs on the lines below, indented, with a blank
    /// line between entries. The `[default: ..]`-style notes are a paragraph of their own, and the possible
    /// values with descriptions are a final block of already formatted lines.
    let private longTable (width: int option) (rows: (string * string list * string list) list) : string list =
        let body (paras: string list) (values: string list) =
            paras
            |> List.map (fun p ->
                match width with
                | Some w -> Width.wrapIndented nextLineIndent nextLineIndent w p
                | None -> p.Split('\n') |> List.ofArray |> List.map (fun l -> (nextLineIndent + l).TrimEnd()))
            |> fun blocks -> joinBlank (if values.IsEmpty then blocks else blocks @ [ values ])
        rows
        |> List.map (fun (styled, paras, values) ->
            ("  " + styled) :: (if paras.IsEmpty && values.IsEmpty then [] else body paras values))
        |> joinBlank

    /// An option without a short name is indented so the long names line up: `    --name`.
    let private paddedLabel (a: HelpArg) : LabelPart list =
        if a.Arg.Index.IsNone && a.Arg.Short.IsNone && a.Arg.VisibleShortAliases.IsEmpty && a.Arg.Long.IsSome then
            LabelPart.Text "    " :: a.Label
        else
            a.Label

    // --- the page ---

    /// `args` in help order: by `displayOrder`, then as given, or alphabetically with `Command.sortHelp`.
    let orderArgs (cmd: Command) (args: Arg list) : Arg list =
        let key (a: Arg) =
            (match a.Long, a.Short with
             | Some l, _ -> l
             | None, Some s -> string s
             | None, None -> a.Id)
                .ToLowerInvariant()
        if cmd.SortHelp then args |> List.sortBy (fun a -> a.DisplayOrder, key a)
        else args |> List.sortBy (fun a -> a.DisplayOrder)

    /// `subs` in help order: by `displayOrder`, then as given, or alphabetically with `Command.sortHelp`.
    let orderCommands (cmd: Command) (subs: Command list) : Command list =
        if cmd.SortHelp then subs |> List.sortBy (fun s -> s.DisplayOrder, s.Name.ToLowerInvariant())
        else subs |> List.sortBy (fun s -> s.DisplayOrder)

    /// The model of one arg. `inc` includes what the arg hides (`IncludeHidden`).
    let private helpArg (inc: bool) (long: bool) (builtin: bool) (inherited: bool) (configKey: string option) (a: Arg) : HelpArg =
        let takes = Arg.takesValue a
        let values = if a.HidePossibleValues && not inc then [] else (if inc then a.PossibleValues else Arg.visibleValues a)
        let label =
            match argSegs a with
            | LabelPart.Text "    " :: rest -> rest
            | segs -> segs
        { Arg = a
          Label = label
          Builtin = builtin
          Inherited = inherited
          Hidden = Arg.hiddenIn long a
          Paragraphs =
            if long then paragraphs (defaultArg (longText a) "") else Option.toList (shortText a)
          Default =
            match Arg.defaultOf a with
            | Some d when takes && (inc || not a.HideDefaultValue) -> Some d
            | _ -> None
          DefaultMissing =
            match a.DefaultMissing with
            | Some d when takes -> Some d
            | _ -> None
          Env =
            match a.Env with
            | Some e when inc || not a.HideEnv -> Some e
            | _ -> None
          Config = (if inc || not a.HideConfigKey then configKey else None)
          PossibleValues = values }

    /// What help shows for `cmd`, as data (see `HelpPage`). `globals` are the global args it inherits. `long`
    /// is the `--help` variant. Hidden args, commands and possible values are left out unless `inc`.
    let pageWith (inc: bool) (long: bool) (path: string) (cmd: Command) (globals: Arg list) : HelpPage =
        let cmd = EnvPrefix.resolve cmd
        let m = messagesOf cmd
        let shown (a: Arg) = inc || not (Arg.hiddenIn long a)
        // The config key an arg is shown with (`Command.showConfigKeys`): its own key in this command's section,
        // or the root-level key of an inherited global.
        let section = path.Split(' ') |> List.ofArray |> List.tail
        let configKeyOf (isInherited: bool) (a: Arg) : string option =
            if cmd.ShowConfigKeys then Config.candidateKeys section isInherited a |> List.tryLast else None
        let own = cmd.Args |> List.filter shown
        let positionals =
            own
            |> List.filter (fun a -> a.Index.IsSome)
            |> List.sortBy (fun a -> a.Index.Value)
            |> List.map (fun a -> helpArg inc long false false (configKeyOf false a) a)
        let options =
            (let ownOpts = own |> List.filter (fun a -> a.Index.IsNone)
             let inheritedOpts = globals |> List.filter shown
             // Own args and inherited globals are ordered together; the order tells them apart again.
             orderArgs cmd (ownOpts @ inheritedOpts)
             |> List.map (fun a ->
                 let isInherited = List.exists (fun g -> obj.ReferenceEquals(g, a)) inheritedOpts
                 helpArg inc long false isInherited (configKeyOf isInherited a) a))
            @ (builtins cmd
               |> List.map (fun a -> helpArg inc long true false None (if a.Id = "help" then builtinHelp m long else a)))
        let plain = options |> List.filter (fun a -> a.Arg.HelpHeading.IsNone)
        let headings = options |> List.choose (fun a -> a.Arg.HelpHeading) |> List.distinct
        let nonEmpty (heading: string) (items: 'T list) =
            if items.IsEmpty then [] else [ { Heading = heading; Items = items } ]
        let subs = cmd.Subcommands |> List.filter (fun s -> inc || not s.HiddenCommand) |> orderCommands cmd
        let subOf (s: Command) : HelpCommand =
            { Name = s.Name
              Aliases = s.CommandAliases
              About = s.About
              Hidden = s.HiddenCommand
              Builtin = false
              Default = (cmd.DefaultSubcommand = Some s.Name)
              Deprecated = s.Deprecated }
        let helpSub : HelpCommand =
            { Name = "help"
              Aliases = []
              About = Some m.HelpSubcommand
              Hidden = false
              Builtin = true
              Default = false
              Deprecated = None }
        // The default subcommand's own args, listed under the root's so `app --help` shows what `app --port 80` takes.
        let defaultArgs =
            match cmd.DefaultSubcommand |> Option.bind (fun n -> cmd.Subcommands |> List.tryFind (fun s -> s.Name = n)) with
            | Some d ->
                let ownOf (a: Arg) = inc || not (Arg.hiddenIn long a)
                let items =
                    (d.Args |> List.filter (fun a -> a.Index.IsSome && ownOf a) |> List.sortBy (fun a -> a.Index.Value))
                    @ (d.Args |> List.filter (fun a -> a.Index.IsNone && ownOf a) |> orderArgs d)
                    |> List.map (fun a -> helpArg inc long false false None a)
                if items.IsEmpty then [] else [ { Heading = m.HeadingDefaultCommand d.Name; Items = items } ]
            | None -> []
        { Path = path
          Long = long
          Before = cmd.BeforeHelp
          About = (if long then (match cmd.LongAbout with Some _ as l -> l | None -> cmd.About) else cmd.About)
          Usage = usageOf path cmd globals
          Commands =
            (if subs.IsEmpty then
                 []
             else
                 { Heading = m.HeadingCommands
                   Items = (subs |> List.filter (fun s -> s.CommandHelpHeading.IsNone) |> List.map subOf) @ (if cmd.DisableHelpSubcommand then [] else [ helpSub ]) }
                 :: (subs
                     |> List.choose (fun s -> s.CommandHelpHeading)
                     |> List.distinct
                     |> List.map (fun name ->
                         { Heading = name
                           Items = subs |> List.filter (fun s -> s.CommandHelpHeading = Some name) |> List.map subOf })))
          Args =
            nonEmpty m.HeadingArguments positionals
            @ nonEmpty m.HeadingOptions plain
            @ (headings
               |> List.map (fun name ->
                   { Heading = name; Items = options |> List.filter (fun a -> a.Arg.HelpHeading = Some name) }))
            @ defaultArgs
          Examples = (if long then cmd.Examples else [])
          After = cmd.AfterHelp }

    /// What `-h` (or, with `long`, `--help`) shows for `cmd`, as data. `globals` are the global args it
    /// inherits.
    let page (long: bool) (path: string) (cmd: Command) (globals: Arg list) : HelpPage =
        pageWith false long path cmd globals

    /// Draw a page in `theme`, wrapped to `width` columns (`None` = no wrapping). The built-in renderer.
    let renderPage (ctx: HelpContext) (page: HelpPage) : string =
        let theme, width = ctx.Theme, ctx.Width
        let m = ctx.Messages
        let long = page.Long
        let hasLongLayout =
            long
            && page.Args
               |> List.exists (fun g -> g.Items |> List.exists (fun a -> a.Arg.LongHelp.IsSome || hasValueHelp a))
        let argTable (xs: HelpArg list) : string list =
            if hasLongLayout then
                xs
                |> List.map (fun a ->
                    let notes = extras m long a
                    let paras = a.Paragraphs @ (if notes.IsEmpty then [] else [ String.concat " " notes ])
                    styledOf theme (paddedLabel a), paras, valueList m width a)
                |> longTable width
            else
                table
                    width
                    (xs
                     |> List.map (fun a ->
                         let segs = paddedLabel a
                         plainOf segs, styledOf theme segs, annotate m a long))
        let subTable (xs: HelpCommand list) : string list =
            table
                width
                (xs
                 |> List.map (fun s ->
                     let names = s.Name :: s.Aliases
                     String.concat ", " names,
                     String.concat ", " (names |> List.map (nameStyle theme)),
                     String.concat " " (List.filter (fun x -> x <> "") [ defaultArg s.About ""; (if s.Default then m.NoteDefaultCommand else ""); (if s.Deprecated.IsSome then m.NoteDeprecated else "") ])))
        let h (text: string) = heading theme text
        let block (text: string) =
            (match width with
             | Some w -> Width.wrap w text
             | None -> [ text ])
            @ [ "" ]
        let sections =
            [ (match page.Before with
               | Some b -> block b
               | None -> [])
              (match page.About with
               | Some a -> block a
               | None -> [])
              [ renderUsage m theme width page.Usage; "" ]
              (page.Commands |> List.collect (fun g -> h (g.Heading + m.HeadingColon) :: subTable g.Items @ [ "" ]))
              (page.Args |> List.collect (fun g -> h (g.Heading + m.HeadingColon) :: argTable g.Items @ [ "" ]))
              (if page.Examples.IsEmpty then []
               else
                   let anyDesc = page.Examples |> List.exists (fun (_, d) -> d <> "")
                   let entry (line: string, desc: string) =
                       (if desc = "" then []
                        else
                            match width with
                            | Some w -> Width.wrapIndented "  # " "  # " w desc
                            | None -> [ "  # " + desc ])
                       @ [ "  " + line ]
                   let entries = page.Examples |> List.map entry
                   h (m.HeadingExamples + m.HeadingColon) :: (if anyDesc then joinBlank entries else List.concat entries) @ [ "" ])
              (match page.After with
               | Some a -> block a
               | None -> []) ]
        (sections |> List.concat |> String.concat "\n").TrimEnd() + "\n"

    /// Full help text for a command, drawn in `theme`. `globals` are inherited global args.
    let renderThemed (theme: Theme) (path: string) (cmd: Command) (globals: Arg list) (long: bool) : string =
        renderPage { Theme = theme; Width = cmd.HelpWidth; Messages = messagesOf cmd } (page long path cmd globals)

    /// Help for a command as `-h`, `--help` and `help <sub>` show it: the command's renderer
    /// (`Command.helpRenderer`) draws its page, or the built-in layout when it has none. `theme` is the theme to
    /// draw in and the width is the command's help width.
    let show (theme: Theme) (path: string) (cmd: Command) (globals: Arg list) (long: bool) : string =
        let render = defaultArg cmd.HelpRenderer renderPage
        render { Theme = theme; Width = cmd.HelpWidth; Messages = messagesOf cmd } (page long path cmd globals)

    /// The usage of `cmd` as an error carries it: the usage line and the width to wrap it to. Built only when
    /// an error is raised.
    let errorUsage (path: string) (cmd: Command) (globals: Arg list) : ErrorUsage =
        { Usage = usageOf path cmd globals; Width = cmd.HelpWidth }

    /// The help `-h` (or, with `long`, `--help`) shows for `cmd`, as a `ParseError.DisplayHelp` carries it.
    let request (long: bool) (path: string) (cmd: Command) (globals: Arg list) : HelpRequest =
        { Page = page long path cmd globals; Width = cmd.HelpWidth }

    /// Full help text for a command, in the default theme when `colour` is true. `globals` are inherited global
    /// args. See `renderThemed`.
    let renderWith (colour: bool) (path: string) (cmd: Command) (globals: Arg list) (long: bool) : string =
        renderThemed (ofColour colour) path cmd globals long

    /// Full help text for a command. `globals` are inherited global args.
    let render (path: string) (cmd: Command) (globals: Arg list) (long: bool) : string =
        renderWith false path cmd globals long

    /// What `-V` prints: the path and the version (the long version when that is all there is).
    let versionText (path: string) (cmd: Command) : string =
        path + " " + (match cmd.VersionText, cmd.LongVersion with
                      | Some v, _ -> v
                      | None, Some l -> l
                      | None, None -> "") + "\n"

    /// What `--version` prints: the path and the long version, or the version when there is no long one.
    let longVersionText (path: string) (cmd: Command) : string =
        match cmd.LongVersion with
        | Some l -> path + " " + l + "\n"
        | None -> versionText path cmd
