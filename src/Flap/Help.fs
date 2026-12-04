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

    /// A piece of a label, so its plain width and its styled text can both be produced.
    type internal Seg =
        | Lit of string
        | Name of string
        | Ph of string

    let private plainOf (segs: Seg list) : string =
        segs |> List.map (fun s -> match s with Lit t | Name t | Ph t -> t) |> String.concat ""

    let private styledOf (theme: Theme) (segs: Seg list) : string =
        segs
        |> List.map (fun s ->
            match s with
            | Lit t -> t
            | Name t -> nameStyle theme t
            | Ph t -> placeholder theme t)
        |> String.concat ""

    let private builtinHelp (long: bool) : Arg =
        { Arg.create "help" with
            Short = Some 'h'
            Long = Some "help"
            Action = Help
            MinValues = 0
            MaxValues = 0
            HelpText = Some(if long then "Print help (see a summary with '-h')" else "Print help (see more with '--help')") }

    let private builtinVersion : Arg =
        { Arg.create "version" with
            Short = Some 'V'
            Long = Some "version"
            Action = Version
            MinValues = 0
            MaxValues = 0
            HelpText = Some "Print version" }

    /// Built-in help/version flags for a command.
    let builtins (cmd: Command) : Arg list =
        (if cmd.HelpFlag then [ builtinHelp false ] else [])
        @ (if cmd.VersionFlag && cmd.VersionText.IsSome then [ builtinVersion ] else [])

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

    /// Display name of an arg in messages, e.g. `--name <NAME>` or `<FILE>`.
    let argDisplay (a: Arg) : string =
        match a.Index, a.Long, a.Short with
        | Some _, _, _ -> "<" + valueNameOf a + ">"
        | None, Some l, _ -> "--" + l
        | None, None, Some s -> "-" + string s
        | _ -> a.Id

    let internal argSegs (a: Arg) : Seg list =
        match a.Index with
        | Some _ -> [ Ph("<" + valueNameOf a + (if a.MaxValues > 1 then ">..." else ">")) ]
        | None ->
            // Long aliases follow the primary long name, like subcommand aliases: `-c, --colour, --color`.
            // A negatable flag shows both spellings at once: `--[no-]color`.
            let longName (l: string) = Name((if a.Negatable then "--[no-]" else "--") + l)
            let aliasSegs =
                match a.Long with
                | Some _ -> a.Aliases |> List.collect (fun al -> [ Lit ", "; longName al ])
                | None -> []
            let names =
                match a.Short, a.Long with
                | Some s, Some l -> [ Name("-" + string s); Lit ", "; longName l ] @ aliasSegs
                | Some s, None -> [ Name("-" + string s) ]
                | None, Some l -> [ Lit "    "; longName l ] @ aliasSegs
                | None, None -> [ Name a.Id ]
            // `--opt <V>`, `--opt=<V>` (requireEquals), `--opt [<V>]` / `--opt[=<V>]` (optional value).
            let valueSegs =
                let v = "<" + valueNameOf a + ">"
                match a.DefaultMissing, a.RequireEquals with
                | Some _, true -> [ Lit "[="; Ph v; Lit "]" ]
                | Some _, false -> [ Lit " ["; Ph v; Lit "]" ]
                | None, true -> [ Lit "="; Ph v ]
                | None, false -> [ Lit " "; Ph v ]
            if Arg.takesValue a then names @ valueSegs else names

    /// `sub` with the help width of its parent `parent` (only the root command's setting is used).
    let inheritWidth (parent: Command) (sub: Command) : Command = { sub with HelpWidth = parent.HelpWidth }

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

    /// `Usage: app --name <NAME> [OPTIONS] <ARG> [COMMAND]`, drawn in `theme`. Required options
    /// (and required groups of options, as `<--a|--b>`) are listed by name, including the required global args
    /// in `globals` (the ones the command inherits); `[OPTIONS]` stands for the rest and is left out when there
    /// are none. Wrapped to the command's help width with continuation lines aligned after `Usage: `.
    let usageWithGlobalsThemed (theme: Theme) (path: string) (cmd: Command) (globals: Arg list) : string =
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
            if cmd.Subcommands.IsEmpty then []
            elif cmd.SubcommandRequired then [ "<COMMAND>" ]
            else [ "[COMMAND]" ]
        let groupParts =
            groups
            |> List.map (fun (g, ms) ->
                "<" + (ms |> List.map usageOption |> String.concat "|") + ">" + (if g.Multiple then "..." else ""))
        let parts =
            [ nameStyle theme path ]
            @ ((List.map usageOption required @ groupParts
                @ (if hasOpts then [ "[OPTIONS]" ] else [])
                @ positionals @ sub)
               |> List.map (placeholder theme))
        let line = heading theme "Usage:" + " " + String.concat " " parts
        match cmd.HelpWidth with
        | Some w -> Width.wrapIndented "" (String.replicate 7 " ") w line |> String.concat "\n"
        | None -> line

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
    let private hasValueHelp (a: Arg) : bool =
        not a.HidePossibleValues && Arg.visibleValues a |> List.exists (fun pv -> pv.Help.IsSome)

    /// The `[default: ..]`-style notes. With `--help` (`long`), possible values that have descriptions are
    /// not noted here: they get a `Possible values:` list of their own (see `valueList`).
    let private extras (long: bool) (a: Arg) : string list =
        (match a.Default with
         | Some d when Arg.takesValue a && not a.HideDefaultValue -> [ "[default: " + d + "]" ]
         | _ -> [])
        @ (match a.DefaultMissing with
           | Some d when Arg.takesValue a -> [ "[default missing: " + d + "]" ]
           | _ -> [])
        @ (match a.Env with
           | Some e when not a.HideEnv -> [ "[env: " + e + "]" ]
           | _ -> [])
        @ (match Arg.visibleValues a with
           | [] -> []
           | _ when a.HidePossibleValues || (long && hasValueHelp a) -> []
           | vs -> [ "[possible values: " + (vs |> List.map (fun pv -> pv.Name) |> String.concat ", ") + "]" ])

    /// The `Possible values:` list of the long layout: a `- name: description` line per visible value, wrapped
    /// with the description hanging under the name. Empty unless a value has a description.
    let private valueList (width: int option) (a: Arg) : string list =
        if not (hasValueHelp a) then
            []
        else
            let flat (h: string) = h.Replace("\r", "").Replace("\n", " ").Trim()
            let entry (pv: PossibleValue) =
                let text =
                    match pv.Help with
                    | Some h when flat h <> "" -> pv.Name + ": " + flat h
                    | _ -> pv.Name
                match width with
                | Some w -> Width.wrapIndented (nextLineIndent + "- ") (nextLineIndent + "  ") w text
                | None -> [ nextLineIndent + "- " + text ]
            (nextLineIndent + "Possible values:") :: (Arg.visibleValues a |> List.collect entry)

    let private annotate (long: bool) (a: Arg) : string =
        let h = defaultArg (if long then longText a else shortText a) ""
        String.concat " " (List.filter (fun s -> s <> "") (h :: extras long a))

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

    /// Full help text for a command, drawn in `theme`. `globals` are inherited global args.
    let renderThemed (theme: Theme) (path: string) (cmd: Command) (globals: Arg list) (long: bool) : string =
        let visible = cmd.Args |> List.filter (fun a -> not (Arg.hiddenIn long a))
        let positionals =
            visible |> List.filter (fun a -> a.Index.IsSome) |> List.sortBy (fun a -> a.Index.Value)
        let allOptions =
            (visible |> List.filter (fun a -> a.Index.IsNone))
            @ (globals |> List.filter (fun a -> not (Arg.hiddenIn long a)))
            @ (builtins cmd |> List.map (fun a -> if a.Id = "help" then builtinHelp long else a))
        let options = allOptions |> List.filter (fun a -> a.HelpHeading.IsNone)
        let headings = allOptions |> List.choose (fun a -> a.HelpHeading) |> List.distinct
        let visibleSubs = cmd.Subcommands |> List.filter (fun s -> not s.HiddenCommand)
        let subs = visibleSubs |> List.filter (fun s -> s.CommandHelpHeading.IsNone)
        let subHeadings = visibleSubs |> List.choose (fun s -> s.CommandHelpHeading) |> List.distinct
        // With `--help`, an arg with long help switches the arg sections to the long layout.
        // A possible value with a description does too, as it is listed one per line.
        let longLayout =
            long && (positionals @ allOptions) |> List.exists (fun a -> a.LongHelp.IsSome || hasValueHelp a)
        let argRow (a: Arg) =
            let segs = argSegs a
            plainOf segs, styledOf theme segs, annotate long a
        let argTable (xs: Arg list) : string list =
            if longLayout then
                xs
                |> List.map (fun a ->
                    let notes = extras long a
                    let paras = paragraphs (defaultArg (longText a) "") @ (if notes.IsEmpty then [] else [ String.concat " " notes ])
                    styledOf theme (argSegs a), paras, valueList cmd.HelpWidth a)
                |> longTable cmd.HelpWidth
            else
                table cmd.HelpWidth (xs |> List.map argRow)
        let subRow (s: Command) =
            let names = s.Name :: s.CommandAliases
            String.concat ", " names, String.concat ", " (names |> List.map (nameStyle theme)), defaultArg s.About ""
        let h (text: string) = heading theme text
        let table = table cmd.HelpWidth
        let block (text: string) = wrapBlock cmd text @ [ "" ]
        let about = if long then (match cmd.LongAbout with Some _ as l -> l | None -> cmd.About) else cmd.About
        let sections =
            [ (match cmd.BeforeHelp with
               | Some b -> block b
               | None -> [])
              (match about with
               | Some a -> block a
               | None -> [])
              [ usageWithGlobalsThemed theme path cmd globals; "" ]
              (if visibleSubs.IsEmpty then []
               else
                   h "Commands:"
                   :: table (
                       (subs |> List.map subRow)
                       @ [ "help", nameStyle theme "help", "Print this message or the help of the given subcommand(s)" ]
                   )
                   @ [ "" ])
              (subHeadings
               |> List.collect (fun name ->
                   let xs = visibleSubs |> List.filter (fun s -> s.CommandHelpHeading = Some name)
                   h (name + ":") :: table (xs |> List.map subRow) @ [ "" ]))
              (if positionals.IsEmpty then []
               else h "Arguments:" :: argTable positionals @ [ "" ])
              (if options.IsEmpty then []
               else h "Options:" :: argTable options @ [ "" ])
              (headings
               |> List.collect (fun name ->
                   let xs = allOptions |> List.filter (fun a -> a.HelpHeading = Some name)
                   h (name + ":") :: argTable xs @ [ "" ]))
              (if not long || cmd.Examples.IsEmpty then []
               else
                   let anyDesc = cmd.Examples |> List.exists (fun (_, d) -> d <> "")
                   let entry (line: string, desc: string) =
                       (if desc = "" then []
                        else
                            match cmd.HelpWidth with
                            | Some w -> Width.wrapIndented "  # " "  # " w desc
                            | None -> [ "  # " + desc ])
                       @ [ "  " + line ]
                   let entries = cmd.Examples |> List.map entry
                   h "Examples:" :: (if anyDesc then joinBlank entries else List.concat entries) @ [ "" ])
              (match cmd.AfterHelp with
               | Some a -> block a
               | None -> []) ]
        (sections |> List.concat |> String.concat "\n").TrimEnd() + "\n"

    /// Full help text for a command, in the default theme when `colour` is true. `globals` are inherited global
    /// args. See `renderThemed`.
    let renderWith (colour: bool) (path: string) (cmd: Command) (globals: Arg list) (long: bool) : string =
        renderThemed (ofColour colour) path cmd globals long

    /// Full help text for a command. `globals` are inherited global args.
    let render (path: string) (cmd: Command) (globals: Arg list) (long: bool) : string =
        renderWith false path cmd globals long

    let versionText (path: string) (cmd: Command) : string =
        path + " " + defaultArg cmd.VersionText "" + "\n"
