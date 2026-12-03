namespace Flap

open Flap.Console

module Help =

    // Colour roles. All no-ops when `colour` is false, so plain output is unchanged.
    let private heading (colour: bool) (text: string) =
        Style.renderIf colour (Style.empty |> Style.bold |> Style.underline) text

    let private nameStyle (colour: bool) (text: string) =
        Style.renderIf colour (Style.empty |> Style.fg Color.Green) text

    let private placeholder (colour: bool) (text: string) =
        Style.renderIf colour (Style.empty |> Style.fg Color.Cyan) text

    /// A piece of a label, so its plain width and its styled text can both be produced.
    type private Seg =
        | Lit of string
        | Name of string
        | Ph of string

    let private plainOf (segs: Seg list) : string =
        segs |> List.map (fun s -> match s with Lit t | Name t | Ph t -> t) |> String.concat ""

    let private styledOf (colour: bool) (segs: Seg list) : string =
        segs
        |> List.map (fun s ->
            match s with
            | Lit t -> t
            | Name t -> nameStyle colour t
            | Ph t -> placeholder colour t)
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

    let private argSegs (a: Arg) : Seg list =
        match a.Index with
        | Some _ -> [ Ph("<" + valueNameOf a + (if a.MaxValues > 1 then ">..." else ">")) ]
        | None ->
            // Long aliases follow the primary long name, like subcommand aliases: `-c, --colour, --color`.
            let aliasSegs =
                match a.Long with
                | Some _ -> a.Aliases |> List.collect (fun al -> [ Lit ", "; Name("--" + al) ])
                | None -> []
            let names =
                match a.Short, a.Long with
                | Some s, Some l -> [ Name("-" + string s); Lit ", "; Name("--" + l) ] @ aliasSegs
                | Some s, None -> [ Name("-" + string s) ]
                | None, Some l -> [ Lit "    "; Name("--" + l) ] @ aliasSegs
                | None, None -> [ Name a.Id ]
            if Arg.takesValue a then names @ [ Lit " "; Ph("<" + valueNameOf a + ">") ] else names

    /// `Usage: app [OPTIONS] <ARG> [COMMAND]`, coloured when `colour` is true.
    let usageWith (colour: bool) (path: string) (cmd: Command) : string =
        let hasOpts = (builtins cmd @ cmd.Args) |> List.exists (fun a -> a.Index.IsNone && not a.Hidden)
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
        let parts =
            [ nameStyle colour path ]
            @ ((if hasOpts then [ "[OPTIONS]" ] else []) @ positionals @ sub |> List.map (placeholder colour))
        heading colour "Usage:" + " " + String.concat " " parts

    /// `Usage: app [OPTIONS] <ARG> [COMMAND]`
    let usage (path: string) (cmd: Command) : string = usageWith false path cmd

    /// Rows are (plain label, styled label, help). Columns are aligned on the plain label so
    /// escape codes never affect the padding.
    let private table (rows: (string * string * string) list) : string list =
        let w = if rows.IsEmpty then 0 else rows |> List.map (fun (l, _, _) -> l.Length) |> List.max
        rows
        |> List.map (fun (l, styled, h) ->
            if h = "" then "  " + styled
            else "  " + styled + String.replicate (w - l.Length) " " + "  " + h)

    let private annotate (a: Arg) : string =
        let h = defaultArg a.HelpText ""
        let extra =
            (match a.Default with
             | Some d when Arg.takesValue a -> [ "[default: " + d + "]" ]
             | _ -> [])
            @ (match a.Env with
               | Some e -> [ "[env: " + e + "]" ]
               | None -> [])
            @ (if a.PossibleValues.IsEmpty then [] else [ "[possible values: " + String.concat ", " a.PossibleValues + "]" ])
        String.concat " " (List.filter (fun s -> s <> "") (h :: extra))

    /// Full help text for a command, coloured when `colour` is true. `globals` are inherited global args.
    let renderWith (colour: bool) (path: string) (cmd: Command) (globals: Arg list) (long: bool) : string =
        let visible = cmd.Args |> List.filter (fun a -> not a.Hidden)
        let positionals =
            visible |> List.filter (fun a -> a.Index.IsSome) |> List.sortBy (fun a -> a.Index.Value)
        let allOptions =
            (visible |> List.filter (fun a -> a.Index.IsNone))
            @ (globals |> List.filter (fun a -> not a.Hidden))
            @ (builtins cmd |> List.map (fun a -> if a.Id = "help" then builtinHelp long else a))
        let options = allOptions |> List.filter (fun a -> a.HelpHeading.IsNone)
        let headings = allOptions |> List.choose (fun a -> a.HelpHeading) |> List.distinct
        let visibleSubs = cmd.Subcommands |> List.filter (fun s -> not s.HiddenCommand)
        let subs = visibleSubs |> List.filter (fun s -> s.CommandHelpHeading.IsNone)
        let subHeadings = visibleSubs |> List.choose (fun s -> s.CommandHelpHeading) |> List.distinct
        let argRow (a: Arg) =
            let segs = argSegs a
            plainOf segs, styledOf colour segs, annotate a
        let subRow (s: Command) =
            let names = s.Name :: s.CommandAliases
            String.concat ", " names, String.concat ", " (names |> List.map (nameStyle colour)), defaultArg s.About ""
        let h (text: string) = heading colour text
        let about = if long then (match cmd.LongAbout with Some _ as l -> l | None -> cmd.About) else cmd.About
        let sections =
            [ (match cmd.BeforeHelp with
               | Some b -> [ b; "" ]
               | None -> [])
              (match about with
               | Some a -> [ a; "" ]
               | None -> [])
              [ usageWith colour path cmd; "" ]
              (if visibleSubs.IsEmpty then []
               else
                   h "Commands:"
                   :: table (
                       (subs |> List.map subRow)
                       @ [ "help", nameStyle colour "help", "Print this message or the help of the given subcommand(s)" ]
                   )
                   @ [ "" ])
              (subHeadings
               |> List.collect (fun name ->
                   let xs = visibleSubs |> List.filter (fun s -> s.CommandHelpHeading = Some name)
                   h (name + ":") :: table (xs |> List.map subRow) @ [ "" ]))
              (if positionals.IsEmpty then []
               else h "Arguments:" :: table (positionals |> List.map argRow) @ [ "" ])
              (if options.IsEmpty then []
               else h "Options:" :: table (options |> List.map argRow) @ [ "" ])
              (headings
               |> List.collect (fun name ->
                   let xs = allOptions |> List.filter (fun a -> a.HelpHeading = Some name)
                   h (name + ":") :: table (xs |> List.map argRow) @ [ "" ]))
              (match cmd.AfterHelp with
               | Some a -> [ a; "" ]
               | None -> []) ]
        (sections |> List.concat |> String.concat "\n").TrimEnd() + "\n"

    /// Full help text for a command. `globals` are inherited global args.
    let render (path: string) (cmd: Command) (globals: Arg list) (long: bool) : string =
        renderWith false path cmd globals long

    let versionText (path: string) (cmd: Command) : string =
        path + " " + defaultArg cmd.VersionText "" + "\n"
