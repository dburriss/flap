namespace Flap

/// Pure model shared by the static script generators (`Completions`) and the runtime
/// completion engine (`Complete`). Internal: not part of the public API.
module internal CompletionModel =


    /// What to complete for a value: fixed values (visible ones, with their descriptions) and/or a path kind
    /// ('f' = any path/file, 'd' = directory).
    /// `Dynamic` means the arg has a runtime completer: the generated script calls back into the program.
    type ValueSpec = { Values: Candidate list; Path: char option; Exts: string list; Dir: Directive; Dynamic: bool }

    /// A positional completion slot: 0-based first/last value slot (None = unbounded).
    type Slot = { First: int; Last: int option; Spec: ValueSpec }

    /// A command in the tree, with the args it accepts (own args + inherited globals, like the parser).
    type Ctx = { CtxId: string; Path: string list; Cmd: Command; Args: Arg list; Msgs: Messages }

    let ident (s: string) = s.Replace('-', '_')

    let rec contexts (m: Messages) (id: string) (path: string list) (inherited: Arg list) (cmd: Command) : Ctx list =
        // A passthrough inherits no globals: the program behind it parses its own command line.
        let inh = if cmd.Passthrough then [] else inherited |> List.filter (fun g -> not (cmd.Args |> List.exists (fun a -> a.Id = g.Id)))
        let child = inh @ (cmd.Args |> List.filter (fun a -> a.Global))
        { CtxId = id; Path = path; Cmd = cmd; Args = cmd.Args @ inh; Msgs = m }
        :: (cmd.Subcommands |> List.collect (fun s -> contexts m (id + "__" + ident s.Name) (path @ [ s.Name ]) child (Help.inheritFrom cmd s)))

    let all (m: Messages) (cmd: Command) = contexts m (ident cmd.Name) [ cmd.Name ] [] cmd

    /// (word, child id) pairs for every subcommand name/alias of a context.
    let transitionsOf (ctx: Ctx) : (string * string) list =
        ctx.Cmd.Subcommands
        |> List.collect (fun s -> Help.commandNames s |> List.map (fun n -> n, ctx.CtxId + "__" + ident s.Name))

    /// The `--no-<long>` flag a negatable arg accepts, as an arg of its own (so every generator lists it).
    let negation (a: Arg) : Arg =
        { Arg.create ("no-" + a.Id) with
            Long = a.Long |> Option.map (fun l -> "no-" + l)
            Aliases = a.Aliases |> List.map (fun l -> "no-" + l)
            HelpText = a.Long |> Option.map (fun l -> "Disable --" + l)
            Action = SetTrue
            MinValues = 0
            MaxValues = 0
            Hidden = Arg.hiddenEverywhere a }

    let visibleOptions (ctx: Ctx) : Arg list =
        (Help.builtins ctx.Msgs ctx.Cmd @ ctx.Args)
        |> List.collect (fun a -> if a.Negatable && a.Long.IsSome then [ a; negation a ] else [ a ])
        |> List.filter (fun a -> a.Index.IsNone && not (Arg.hiddenEverywhere a))

    let flagsOf (ctx: Ctx) : string list =
        visibleOptions ctx
        |> List.collect (fun a ->
            (a.Short |> Option.map (fun c -> "-" + string c) |> Option.toList)
            @ (a.VisibleShortAliases |> List.map (fun c -> "-" + string c))
            @ (a.Long |> Option.map (fun l -> "--" + l) |> Option.toList))

    let subNames (cmd: Command) =
        cmd.Subcommands |> List.filter (fun s -> not s.HiddenCommand) |> List.collect (fun s -> s.Name :: s.CommandAliases)

    /// All spellings of an option the parser accepts, hidden ones included (they still take a value): `-s`,
    /// `--long`, `--alias`.
    let optNames (a: Arg) : string list =
        (Arg.shortNames a |> List.map (fun c -> "-" + string c))
        @ (Arg.longNames a |> List.map (fun l -> "--" + l))

    let pathOf (a: Arg) : char option =
        match a.ValueHint with
        | Some AnyPath
        | Some FilePath -> Some 'f'
        | Some(FileWithExt _) -> Some 'f'
        | Some DirPath -> Some 'd'
        | Some Other
        | None -> None

    /// The extensions a `FileWithExt` hint allows (without dots or empty entries), else none.
    let extsOf (a: Arg) : string list =
        match a.ValueHint with
        | Some(FileWithExt exts) -> exts |> List.map (fun e -> e.TrimStart '.') |> List.filter (fun e -> e <> "")
        | _ -> []

    let specOf (a: Arg) : ValueSpec option =
        let values = Arg.visibleValues a |> List.map (fun pv -> { Value = pv.Name; Help = pv.Help })
        let spec = { Values = values; Path = pathOf a; Exts = extsOf a; Dir = a.Directive; Dynamic = a.Completer.IsSome }
        if spec.Values.IsEmpty && spec.Path.IsNone && not spec.Dynamic then None else Some spec

    /// The directive as the letters the scripts keep in `dir`: `n` no space, `f` no file fallback, `o` keep order.
    let dirLetters (d: Directive) : string =
        (if d.NoSpace then "n" else "") + (if d.NoFileFallback then "f" else "") + (if d.KeepOrder then "o" else "")

    /// Whether any of the values has a description (shells that show descriptions then get them).
    let described (vs: Candidate list) : bool = vs |> List.exists (fun c -> c.Help.IsSome)

    /// Visible value-taking options.
    let anyValueOptions (ctx: Ctx) : Arg list =
        visibleOptions ctx |> List.filter Arg.takesValue

    /// Visible value-taking options that consume the next word (not those that need `--opt=value`).
    let valueOptions (ctx: Ctx) : Arg list =
        anyValueOptions ctx |> List.filter (fun a -> not a.RequireEquals)

    /// Value-taking options with something to complete, with all their spellings.
    let optionSpecs (ctx: Ctx) : (string list * ValueSpec) list =
        anyValueOptions ctx |> List.choose (fun a -> specOf a |> Option.map (fun s -> optNames a, s))

    let unbounded = 100000

    let slots (ctx: Ctx) : Slot list =
        ctx.Args
        |> List.filter (fun a -> a.Index.IsSome)
        |> List.sortBy (fun a -> a.Index.Value)
        |> List.fold
            (fun (start, acc) a ->
                let n = max 1 a.MaxValues
                let last = if n >= unbounded then None else Some(start + n - 1)
                let next = if n >= unbounded then start + 1 else start + n
                let acc =
                    match specOf a with
                    | Some s when not (Arg.hiddenEverywhere a) -> acc @ [ { First = start; Last = last; Spec = s } ]
                    | _ -> acc
                next, acc)
            (0, [])
        |> snd
