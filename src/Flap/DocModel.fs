namespace Flap

/// Pure model shared by the documentation generators (`Docs`): the command tree as the help shows it. It is
/// built on the same pieces as `Help` (usage line, texts, built-in flags, label segments) and on the
/// `CompletionModel` view of the tree (own args plus inherited globals). Internal: not part of the public API.
module internal DocModel =

    open CompletionModel

    /// A fact about an arg that help shows in brackets (`[default: x]`).
    type Note =
        | NRequired
        | NHidden
        | NDefault of string
        | NDefaultMissing of string
        | NEnv of string
        | NConfig of string
        | NValues of string list

    type DocNode =
        { Path: string list
          Cmd: Command
          /// The usage line without `Usage: `, never wrapped.
          Usage: string
          /// Before-help, the long about (or about) and after-help, as paragraphs.
          Description: string list
          Positionals: HelpArg list
          /// Own options, then the built-in `-h` / `-V`.
          Options: HelpArg list
          /// Global options of the parent commands.
          Inherited: HelpArg list
          Subs: DocNode list }

    /// The possible values to list one per line: only when at least one has a description.
    let values (a: HelpArg) : PossibleValue list =
        if a.PossibleValues |> List.exists (fun v -> v.Help.IsSome) then a.PossibleValues else []

    /// The facts help shows in brackets: `[required] [default: x] [env: X] [possible values: a, b]`.
    let notes (a: HelpArg) : Note list =
        let described = not (values a).IsEmpty
        (if a.Required then [ NRequired ] else [])
        @ (if a.Hidden then [ NHidden ] else [])
        @ (match a.Default with
           | Some d -> [ NDefault d ]
           | None -> [])
        @ (match a.DefaultMissing with
           | Some d -> [ NDefaultMissing d ]
           | None -> [])
        @ (match a.Env with
           | Some e -> [ NEnv e ]
           | None -> [])
        @ (match a.Config with
           | Some k -> [ NConfig k ]
           | None -> [])
        @ (if a.PossibleValues.IsEmpty || described then []
           else [ NValues(a.PossibleValues |> List.map (fun v -> if v.Hidden then v.Name + " (hidden)" else v.Name)) ])

    // The docs describe `-h` as "Print help", not the hint help prints.
    let private plainHelp (a: HelpArg) : HelpArg =
        if a.Builtin && a.Id = "help" then
            { a with
                Arg = { a.Arg with HelpText = Some "Print help" }
                Paragraphs = [ "Print help" ] }
        else
            a

    /// The tree of `root`. Hidden args (hidden from `--help`), hidden commands and hidden possible values are
    /// left out unless `includeHidden`.
    let build (m: Messages) (includeHidden: bool) (root: Command) : DocNode =
        let ctxs = CompletionModel.all m root
        let paras (t: string option) = t |> Option.map Help.paragraphs |> Option.defaultValue []
        let rec node (ctx: Ctx) : DocNode =
            let cmd = ctx.Cmd
            // `Ctx.Args` is the command's own args followed by the inherited globals.
            let inherited = ctx.Args |> List.skip cmd.Args.Length
            let path = String.concat " " ctx.Path
            // The same page `--help` is drawn from, with what is hidden from it left in on request.
            let page = Help.pageWith m includeHidden true path cmd inherited
            // A page lists args by heading; the docs keep one list in help order (own args and the inherited
            // globals ordered together, then `-h` / `-V`), and group by heading themselves.
            let order = Help.orderArgs cmd (cmd.Args @ inherited) |> List.map (fun a -> a.Id)
            let rank (a: HelpArg) =
                if a.Builtin then List.length order + (if a.Id = "help" then 0 else 1)
                else List.findIndex (fun id -> id = a.Id) order
            // The help page also lists the default subcommand's own args under the root; they are not the root's
            // (the docs give them on the default's own page), so only the root's own and inherited args are kept.
            let args =
                page.Args
                |> List.collect (fun g -> g.Items)
                |> List.filter (fun a -> a.Builtin || List.contains a.Id order)
                |> List.sortBy rank
                |> List.map plainHelp
            { Path = ctx.Path
              Cmd = cmd
              Usage = page.Usage.Text
              Description = paras page.Before @ paras page.About @ paras page.After
              Positionals = args |> List.filter (fun a -> a.Positional)
              Options = args |> List.filter (fun a -> not a.Positional && not a.Inherited)
              Inherited = args |> List.filter (fun a -> a.Inherited)
              Subs =
                cmd.Subcommands
                |> List.filter (fun s -> includeHidden || not s.HiddenCommand)
                |> Help.orderCommands cmd
                |> List.map (fun s -> ctxs |> List.find (fun c -> c.Path = ctx.Path @ [ s.Name ]) |> node) }
        node (List.head ctxs)

    /// The node and all its descendants, parents first.
    let rec flatten (n: DocNode) : DocNode list = n :: (n.Subs |> List.collect flatten)

    /// A name safe to use in a file name: `app-remote-add`.
    let stem (n: DocNode) : string = String.concat "-" n.Path

    /// All args shown for a node: positionals, options, inherited globals.
    let allArgs (n: DocNode) : HelpArg list = n.Positionals @ n.Options @ n.Inherited

    /// The help's bracketed notes: `[required] [default: x] [env: X] [possible values: a, b]`.
    let noteText (a: HelpArg) : string option =
        let parts =
            notes a
            |> List.map (fun n ->
                match n with
                | NRequired -> "[required]"
                | NHidden -> "[hidden]"
                | NDefault d -> "[default: " + d + "]"
                | NDefaultMissing d -> "[default missing: " + d + "]"
                | NEnv e -> "[env: " + e + "]"
                | NConfig k -> "[config: " + k + "]"
                | NValues vs -> "[possible values: " + String.concat ", " vs + "]")
        if parts.IsEmpty then None else Some(String.concat " " parts)
