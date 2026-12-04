namespace Flap

/// Pure model shared by the documentation generators (`Docs`): the command tree as the help shows it. It is
/// built on the same pieces as `Help` (usage line, texts, built-in flags, label segments) and on the
/// `CompletionModel` view of the tree (own args plus inherited globals). Internal: not part of the public API.
module internal DocModel =

    open CompletionModel

    /// One possible value of an option.
    type DocValue =
        { Name: string
          Aliases: string list
          Help: string option
          Hidden: bool }

    /// A fact about an arg that help shows in brackets (`[default: x]`).
    type Note =
        | NRequired
        | NHidden
        | NDefault of string
        | NDefaultMissing of string
        | NEnv of string
        | NValues of string list

    type DocArg =
        { Arg: Arg
          /// `-h` / `-V`, added by Flap.
          Builtin: bool
          /// `-n, --name <NAME>` as help writes it, in styled pieces.
          Label: Help.Seg list
          /// The long help (or help) split into paragraphs.
          Paragraphs: string list
          Notes: Note list
          /// Possible values to list one per line: only when at least one has a description.
          Values: DocValue list
          /// The env var, unless hidden.
          Env: string option }

    type DocNode =
        { Path: string list
          Cmd: Command
          /// The usage line without `Usage: `, never wrapped.
          Usage: string
          /// Before-help, the long about (or about) and after-help, as paragraphs.
          Description: string list
          Positionals: DocArg list
          /// Own options, then the built-in `-h` / `-V`.
          Options: DocArg list
          /// Global options of the parent commands.
          Inherited: DocArg list
          Subs: DocNode list }

    let private docArg (inc: bool) (builtin: bool) (a: Arg) : DocArg =
        let label =
            match Help.argSegs a with
            | Help.Lit "    " :: rest -> rest
            | segs -> segs
        let values =
            (if inc then a.PossibleValues else Arg.visibleValues a)
            |> List.map (fun pv ->
                { Name = pv.Name; Aliases = pv.Aliases; Help = pv.Help; Hidden = pv.Hidden })
        let shown = if a.HidePossibleValues && not inc then [] else values
        let described = shown |> List.exists (fun v -> v.Help.IsSome)
        let env =
            match a.Env with
            | Some e when inc || not a.HideEnv -> Some e
            | _ -> None
        let takes = Arg.takesValue a
        let notes =
            (if a.Required then [ NRequired ] else [])
            @ (if Arg.hiddenIn true a then [ NHidden ] else [])
            @ (match a.Default with
               | Some d when takes && (inc || not a.HideDefaultValue) -> [ NDefault d ]
               | _ -> [])
            @ (match a.DefaultMissing with
               | Some d when takes -> [ NDefaultMissing d ]
               | _ -> [])
            @ (match env with
               | Some e -> [ NEnv e ]
               | None -> [])
            @ (if shown.IsEmpty || described then []
               else [ NValues(shown |> List.map (fun v -> if v.Hidden then v.Name + " (hidden)" else v.Name)) ])
        { Arg = a
          Builtin = builtin
          Label = label
          Paragraphs = Help.paragraphs (defaultArg (Help.longText a) "")
          Notes = notes
          Values = if described then shown else []
          Env = env }

    let private builtinArgs (inc: bool) (cmd: Command) : DocArg list =
        Help.builtins cmd
        |> List.map (fun a ->
            let a = if a.Id = "help" then { a with HelpText = Some "Print help" } else a
            docArg inc true a)

    /// The tree of `root`. Hidden args (hidden from `--help`), hidden commands and hidden possible values are
    /// left out unless `includeHidden`.
    let build (includeHidden: bool) (root: Command) : DocNode =
        let ctxs = CompletionModel.all root
        let shown (a: Arg) = includeHidden || not (Arg.hiddenIn true a)
        let paras (t: string option) = t |> Option.map Help.paragraphs |> Option.defaultValue []
        let rec node (ctx: Ctx) : DocNode =
            let cmd = ctx.Cmd
            // `Ctx.Args` is the command's own args followed by the inherited globals.
            let inherited = ctx.Args |> List.skip cmd.Args.Length
            let path = String.concat " " ctx.Path
            let usage = Help.usageWithGlobals false path { cmd with HelpWidth = None } inherited
            let own = cmd.Args |> List.filter shown
            { Path = ctx.Path
              Cmd = cmd
              Usage = usage.Substring("Usage: ".Length)
              Description =
                paras cmd.BeforeHelp
                @ paras (match cmd.LongAbout with Some _ as l -> l | None -> cmd.About)
                @ paras cmd.AfterHelp
              Positionals =
                own
                |> List.filter (fun a -> a.Index.IsSome)
                |> List.sortBy (fun a -> a.Index.Value)
                |> List.map (docArg includeHidden false)
              Options =
                (own |> List.filter (fun a -> a.Index.IsNone) |> List.map (docArg includeHidden false))
                @ builtinArgs includeHidden cmd
              Inherited = inherited |> List.filter shown |> List.map (docArg includeHidden false)
              Subs =
                cmd.Subcommands
                |> List.filter (fun s -> includeHidden || not s.HiddenCommand)
                |> List.map (fun s -> ctxs |> List.find (fun c -> c.Path = ctx.Path @ [ s.Name ]) |> node) }
        node (List.head ctxs)

    /// The node and all its descendants, parents first.
    let rec flatten (n: DocNode) : DocNode list = n :: (n.Subs |> List.collect flatten)

    /// A name safe to use in a file name: `app-remote-add`.
    let stem (n: DocNode) : string = String.concat "-" n.Path

    /// All args shown for a node: positionals, options, inherited globals.
    let allArgs (n: DocNode) : DocArg list = n.Positionals @ n.Options @ n.Inherited

    /// The help's bracketed notes: `[required] [default: x] [env: X] [possible values: a, b]`.
    let noteText (a: DocArg) : string option =
        let parts =
            a.Notes
            |> List.map (fun n ->
                match n with
                | NRequired -> "[required]"
                | NHidden -> "[hidden]"
                | NDefault d -> "[default: " + d + "]"
                | NDefaultMissing d -> "[default missing: " + d + "]"
                | NEnv e -> "[env: " + e + "]"
                | NValues vs -> "[possible values: " + String.concat ", " vs + "]")
        if parts.IsEmpty then None else Some(String.concat " " parts)
