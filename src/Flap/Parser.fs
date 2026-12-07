namespace Flap

module Parser =

    // Minimal result builder so the parser reads linearly and stays Fable-friendly.
    type ResultBuilder() =
        member _.Bind(m, f) = Result.bind f m
        member _.Return x = Ok x
        member _.ReturnFrom m = m
        member _.Zero() = Ok()
        member _.Delay f = f
        member _.Run f = f ()
        member _.Combine(a, b) = Result.bind (fun () -> b ()) a

    let result = ResultBuilder()

    type State =
        { Vals: Map<string, string list>
          /// What was typed, per arg id (see `Matches.Occurrences`).
          Occ: Map<string, Occurrence list>
          Src: Map<string, ValueSource>
          Sub: (string * Matches) option
          ForcePositional: bool
          /// Args removed by `overridesWith`: their environment variable is ignored too.
          Overridden: Set<string>
          /// Deprecated items used so far, in order (one per subject).
          Warnings: Warning list
          /// Problems found so far, in the order found, when collecting (`Collect`); empty otherwise. A subcommand's
          /// are appended where it was parsed.
          Errors: ParseError list }

    let private editDistance (a: string) (b: string) : int =
        let n = b.Length
        let mutable prev = Array.init (n + 1) id
        for i in 1 .. a.Length do
            let cur = Array.zeroCreate (n + 1)
            cur.[0] <- i
            for j in 1..n do
                let cost = if a.[i - 1] = b.[j - 1] then 0 else 1
                cur.[j] <- min (min (prev.[j] + 1) (cur.[j - 1] + 1)) (prev.[j - 1] + cost)
            prev <- cur
        prev.[n]

    let suggest (input: string) (candidates: string list) : string option =
        candidates
        |> List.map (fun c -> c, editDistance input c)
        |> List.filter (fun (c, d) -> d <= 2 || d * 3 <= c.Length)
        |> List.sortBy snd
        |> List.tryHead
        |> Option.map fst

    /// A similar value to suggest for `v`, which is not a possible value of `a`: the closest visible name or
    /// alias (hidden values are never suggested). None when the arg has no possible values or `v` is one.
    let private suggestValue (a: Arg) (v: string) : string option =
        if a.PossibleValues.IsEmpty || (Arg.tryFindValue a v).IsSome then
            None
        else
            let spellings = Arg.visibleValues a |> List.collect (fun pv -> pv.Name :: pv.Aliases)
            if a.IgnoreCase then
                let lower (x: string) = x.ToLowerInvariant()
                suggest (lower v) (spellings |> List.map lower)
                |> Option.bind (fun m -> spellings |> List.tryFind (fun x -> lower x = m))
            else
                suggest v spellings

    let private argDisplayName (a: Arg) = Help.argDisplay a

    let private isNegativeNumber (s: string) =
        s.Length > 1 && s.[0] = '-' && System.Char.IsDigit s.[1]

    let private looksLikeFlag (s: string) = s.Length > 1 && s.[0] = '-' && not (isNegativeNumber s)

    /// The subcommand of `c` that `name` stands for, and the spelling it was reached by. A whole name or alias
    /// (hidden ones too) always wins. With `Command.inferSubcommands`, a prefix of the name or a visible alias
    /// of one visible subcommand is that subcommand, and a prefix of several is `Error` with their names.
    let private resolveSubIn (c: Command) (name: string) : Result<(Command * string) option, string list> =
        match c.Subcommands |> List.tryFind (fun s -> List.contains name (Help.commandNames s)) with
        | Some s -> Ok(Some(s, name))
        | None when c.InferSubcommands && name <> "" ->
            let hits =
                c.Subcommands
                |> List.filter (fun s -> not s.HiddenCommand)
                |> List.choose (fun s ->
                    (s.Name :: s.CommandAliases)
                    |> List.tryFind (fun n -> n.StartsWith name)
                    |> Option.map (fun n -> s, n))
            match hits with
            | [] -> Ok None
            | [ one ] -> Ok(Some one)
            | many -> Error(many |> List.map (fun (s, _) -> s.Name))
        | None -> Ok None

    /// What a parse does with a problem.
    type private Mode =
        /// The first problem is the error (`parseCommand`).
        | Strict
        /// A word that fails is skipped and nothing is checked (completions).
        | Lenient
        /// Problems are collected in `State.Errors` and parsing carries on (`parseCommandCollect`).
        | Collect

    /// What the parse of one command level shares between its stages, built once per level by `contextOf`.
    type private Ctx =
        { Env: string -> string option
          Config: Config
          Opts: AppOptions
          /// The subcommand names above this command (`[]` for the root), for config keys.
          Section: string list
          /// The command's name as usage shows it (`app remote add`).
          Path: string
          Cmd: Command
          /// The global args as passed in, and those among them this command does not redefine.
          Globals: Arg list
          Inherited: Arg list
          /// What this command's subcommands inherit.
          ChildGlobals: Arg list
          /// The values of inherited globals typed on the command line above this command (`app --output json sub`),
          /// by arg id. They count as typed here unless typed again here, so the environment, config and defaults do
          /// not fill them in and hide what the user gave.
          Given: Map<string, string list>
          /// The command's own args, then the inherited ones.
          AllArgs: Arg list
          /// The args with an index, in order.
          Positionals: Arg list
          /// The built-in `--help` and `--version` args.
          Builtin: Arg list
          Msgs: Messages
          /// The usage line for errors; built only when an error is raised (a successful parse never computes it).
          Usage: unit -> ErrorUsage
          /// `Command.defaultSubcommand`: the declared default, while no subcommand has been named.
          DefaultSub: Command option
          /// The last positional when it is a `trailingVarArg`.
          Trailing: Arg option
          Mode: Mode
          /// Where in the whole argument list this command's words start.
          Offset: int
          /// This command's words.
          Argv: string list }

    let private contextOf
        (env: string -> string option)
        (config: Config)
        (opts: AppOptions)
        (section: string list)
        (path: string)
        (cmd: Command)
        (globals: Arg list)
        (mode: Mode)
        (offset: int)
        (argv: string list)
        : Ctx =
        let inherited = globals |> List.filter (fun g -> not (cmd.Args |> List.exists (fun a -> a.Id = g.Id)))
        let allArgs = cmd.Args @ inherited
        let msgs = defaultArg opts.Messages Messages.english
        let positionals = allArgs |> List.filter (fun a -> a.Index.IsSome) |> List.sortBy (fun a -> a.Index.Value)
        { Env = env
          Config = config
          Opts = opts
          Section = section
          Path = path
          Cmd = cmd
          Globals = globals
          Inherited = inherited
          ChildGlobals = inherited @ (cmd.Args |> List.filter (fun a -> a.Global))
          Given = Map.empty
          AllArgs = allArgs
          Positionals = positionals
          Builtin = Help.builtins msgs cmd
          Msgs = msgs
          Usage = fun () -> Help.errorUsage msgs path cmd inherited
          DefaultSub = cmd.DefaultSubcommand |> Option.bind (fun n -> cmd.Subcommands |> List.tryFind (fun s -> s.Name = n))
          Trailing = positionals |> List.tryLast |> Option.filter (fun p -> p.TrailingVarArg)
          Mode = mode
          Offset = offset
          Argv = argv }

    let private isDisplay (e: ParseError) =
        match e with
        | DisplayHelp _ | DisplayVersion _ | DisplayOutput _ -> true
        | _ -> false

    // ---- Looking things up ----

    let private findLong (ctx: Ctx) (name: string) =
        (ctx.AllArgs @ ctx.Builtin) |> List.tryFind (fun a -> List.contains name (Arg.longNames a))

    // `--no-<long>` (or `--no-<alias>`) of a negatable flag.
    let private findNegated (ctx: Ctx) (name: string) =
        if name.StartsWith "no-" then
            let rest = name.Substring 3
            ctx.AllArgs |> List.tryFind (fun a -> a.Negatable && List.contains rest (Arg.longNames a))
        else
            None

    let private findShort (ctx: Ctx) (c: char) = (ctx.AllArgs @ ctx.Builtin) |> List.tryFind (fun a -> List.contains c (Arg.shortNames a))

    let private findSub (ctx: Ctx) (name: string) =
        ctx.Cmd.Subcommands |> List.tryFind (fun s -> List.contains name (Help.commandNames s))

    // Record that a deprecated thing was used, once per subject.
    let private warn (st: State) (kind: DeprecationKind) (subject: string) (d: Deprecation) : State =
        if st.Warnings |> List.exists (fun w -> w.Subject = subject) then
            st
        else
            { st with Warnings = st.Warnings @ [ { Kind = kind; Subject = subject; Deprecation = d } ] }

    // `a` was used as `used` (`--old`, `-o`): its own deprecation, or that of the alias it was spelled with.
    let private noteArg (ctx: Ctx) (st: State) (a: Arg) (used: string) : State =
        match a.Deprecated with
        | Some d -> warn st DeprecatedArg (ctx.Msgs.SubjectArgument used) d
        | None ->
            match a.DeprecatedAliases |> List.tryFind (fun (n, _) -> used = "--" + n) with
            | Some(_, d) -> warn st DeprecatedAlias (ctx.Msgs.SubjectAlias used (argDisplayName a)) d
            | None -> st

    // A subcommand named as `tok`: its own deprecation, or that of the alias it was named with.
    let private noteSub (ctx: Ctx) (st: State) (sub: Command) (tok: string) : State =
        let subject = ctx.Path + " " + sub.Name
        match sub.Deprecated with
        | Some d -> warn st DeprecatedSubcommand (ctx.Msgs.SubjectSubcommand subject) d
        | None ->
            match sub.DeprecatedAliases |> List.tryFind (fun (n, _) -> n = tok) with
            | Some(_, d) -> warn st DeprecatedAlias (ctx.Msgs.SubjectSubcommandAlias tok subject) d
            | None -> st

    // Group ids stand for their members.
    let private expand (ctx: Ctx) (ids: string list) : string list =
        let groups = ArgGroup.all ctx.Cmd
        ids
        |> List.collect (fun id ->
            match groups |> List.tryFind (fun g -> g.GroupId = id) with
            | Some g -> g.Members
            | None -> [ id ])

    // A negated negatable flag (`--no-x`, or a false env value) counts as not given for relationships.
    let private present (ctx: Ctx) (st: State) (id: string) =
        match Map.tryFind id st.Src with
        | Some DefaultValue
        | None -> false
        | _ ->
            match ctx.AllArgs |> List.tryFind (fun a -> a.Id = id) with
            | Some a when a.Negatable -> Map.tryFind id st.Vals <> Some [ "false" ]
            | _ -> true

    // Values given on the command line or by environment variable (a default is not a condition).
    let private explicitValues (ctx: Ctx) (st: State) (id: string) : string list =
        match Map.tryFind id st.Src with
        | Some DefaultValue
        | None -> []
        | _ -> Map.tryFind id st.Vals |> Option.defaultValue []

    // Whether arg `id` has `v` (resolved through its possible values, so aliases and case work).
    let private hasValue (ctx: Ctx) (st: State) (id: string) (v: string) : bool =
        let canonical =
            match ctx.AllArgs |> List.tryFind (fun a -> a.Id = id) with
            | Some other -> Arg.tryFindValue other v |> Option.map (fun pv -> pv.Name) |> Option.defaultValue v
            | None -> v
        explicitValues ctx st id |> List.contains canonical

    let private splitRaw (a: Arg) (raw: string) =
        match a.Delimiter with
        | Some d -> raw.Split d |> List.ofArray
        | None -> [ raw ]

    // Where in the argument list a suffix of the words starts (`offset` is where this command's words start).
    let private idxOf (ctx: Ctx) (tokens: string list) = ctx.Offset + ctx.Argv.Length - tokens.Length

    // A new appearance of arg `id`, at word `idx`.
    let private openOcc (occ: Map<string, Occurrence list>) (id: string) (idx: int) =
        let existing = Map.tryFind id occ |> Option.defaultValue []
        Map.add id (existing @ [ { Position = idx; Values = []; Indices = [] } ]) occ

    // A value of the latest appearance of arg `id` (the first value of a positional opens it).
    let private addOcc (occ: Map<string, Occurrence list>) (id: string) (idx: int) (v: string) =
        let existing = Map.tryFind id occ |> Option.defaultValue []
        let updated =
            match List.rev existing with
            | [] -> [ { Position = idx; Values = [ v ]; Indices = [ idx ] } ]
            | last :: before ->
                List.rev ({ last with Values = last.Values @ [ v ]; Indices = last.Indices @ [ idx ] } :: before)
        Map.add id updated occ

    // Validate and store one raw value (after delimiter splitting).
    let private addValue (ctx: Ctx) (st: State) (a: Arg) (src: ValueSource) (idx: int) (raw: string) : Result<State, ParseError> =
        let pieces = splitRaw a raw
        let rec go (st: State) pieces =
            match pieces with
            | [] -> Ok st
            | v :: rest ->
                let bad reason = Error(InvalidValue(argDisplayName a, v, reason, suggestValue a v, (ctx.Usage())))
                match Arg.resolveValueWith ctx.Msgs a v with
                | Error e -> bad e
                | Ok resolved ->
                    // A deprecated possible value warns when typed (or set in the environment), never for a default.
                    let st =
                        match Arg.tryFindValue a v with
                        | Some pv when pv.Deprecated.IsSome && src <> DefaultValue ->
                            warn st DeprecatedValue (ctx.Msgs.SubjectValue v (argDisplayName a)) pv.Deprecated.Value
                        | _ -> st
                    let v = resolved
                    let existing = Map.tryFind a.Id st.Vals |> Option.defaultValue []
                    let isNew = Map.tryFind a.Id st.Src <> Some src
                    let updated =
                        match a.Action with
                        | Append -> (if isNew then [] else existing) @ [ v ]
                        | _ -> if a.Index.IsSome && a.MaxValues > 1 then existing @ [ v ] else [ v ]
                    go
                        { st with
                            Vals = Map.add a.Id updated st.Vals
                            Occ = (if src = CommandLine && idx >= 0 then addOcc st.Occ a.Id idx v else st.Occ)
                            Src = Map.add a.Id src st.Src }
                        rest
        go st pieces

    let private applyFlag (st: State) (a: Arg) : State =
        let set v =
            { st with
                Vals = Map.add a.Id [ v ] st.Vals
                Src = Map.add a.Id CommandLine st.Src }
        match a.Action with
        | SetTrue -> set "true"
        | SetFalse -> set "false"
        | Count ->
            let n =
                match Map.tryFind a.Id st.Vals with
                | Some [ s ] -> int s
                | _ -> 0
            set (string (n + 1))
        | _ -> st

    let private applyNegated (st: State) (a: Arg) : State =
        { st with
            Vals = Map.add a.Id [ "false" ] st.Vals
            Src = Map.add a.Id CommandLine st.Src }

    // `a` was given on the command line: remove the args it overrides, and the given args that override it.
    let private applyOverrides (ctx: Ctx) (st: State) (a: Arg) : State =
        let overriddenBy =
            ctx.AllArgs
            |> List.filter (fun x ->
                x.Id <> a.Id
                && Map.tryFind x.Id st.Src = Some CommandLine
                && (expand ctx x.OverridesWith |> List.contains a.Id))
            |> List.map (fun x -> x.Id)
        (expand ctx a.OverridesWith @ overriddenBy)
        |> List.fold
            (fun st id ->
                { st with
                    Vals = Map.remove id st.Vals
                    Occ = Map.remove id st.Occ
                    Src = Map.remove id st.Src
                    Overridden = Set.add id st.Overridden })
            st

    // The option was given without a value: store its default missing value, checked like a default.
    let private applyMissing (ctx: Ctx) (st: State) (a: Arg) (idx: int) (d: string) : Result<State, ParseError> =
        let bad =
            splitRaw a d
            |> List.tryPick (fun v ->
                match Arg.checkValueWith ctx.Msgs a v with
                | Error e -> Some(InvalidValue(argDisplayName a, v, ctx.Msgs.WhyDefaultMissing e, suggestValue a v, (ctx.Usage())))
                | Ok() -> None)
        match bad with
        | Some e -> Error e
        | None -> addValue ctx st a CommandLine idx d

    // Consume values for an option. `first` is an inline value (from `=` or short cluster).
    // `used` is the spelling on the command line (`--color` or `-c`), for the `requireEquals` tip.
    let private consumeValues (ctx: Ctx) (st: State) (a: Arg) (used: string) (first: string option) (rest: string list) =
        let optIdx = idxOf ctx rest - 1
        let name = argDisplayName a
        let rec more (st: State) (taken: int) (rest: string list) =
            if taken >= a.MaxValues then
                Ok(st, rest)
            else
                match rest with
                // `Command.subcommandPrecedenceOverArg`: once the option has the values it needs, a subcommand name ends them.
                | v :: _ when ctx.Cmd.SubcommandPrecedenceOverArg && taken >= a.MinValues && (findSub ctx v).IsSome ->
                    Ok(st, rest)
                | v :: tl when not (looksLikeFlag v) || (a.AllowHyphenValues && taken = 0 && first.IsNone) ->
                    match addValue ctx st a CommandLine (idxOf ctx rest) v with
                    | Ok st -> more st (taken + 1) tl
                    | Error e -> Error e
                | _ ->
                    if taken < a.MinValues then
                        if taken = 0 then Error(MissingValue(name, (ctx.Usage()))) else Error(TooFewValues(name, (ctx.Usage())))
                    elif taken = 0 && first.IsNone && a.DefaultMissing.IsSome then
                        applyMissing ctx st a optIdx a.DefaultMissing.Value |> Result.map (fun st -> st, rest)
                    else
                        Ok(st, rest)
        // mark present even if no value (optional value)
        let st = { st with Src = Map.add a.Id CommandLine st.Src; Occ = openOcc st.Occ a.Id optIdx }
        match first with
        | Some v ->
            match addValue ctx st a CommandLine optIdx v with
            | Ok st -> more st 1 rest
            | Error e -> Error e
        | None when a.RequireEquals ->
            match a.DefaultMissing with
            | Some d -> applyMissing ctx st a optIdx d |> Result.map (fun st -> st, rest)
            | None ->
                let v =
                    match rest with
                    | v :: _ when not (looksLikeFlag v) -> v
                    | _ -> "<VALUE>"
                Error(RequiresEquals(used, used + "=" + v, (ctx.Usage())))
        | None -> more st 0 rest

    let private helpFor (ctx: Ctx) long =
        DisplayHelp(Help.request ctx.Msgs long ctx.Path ctx.Cmd ctx.Globals)

    let private nextSlot (ctx: Ctx) (st: State) =
        ctx.Positionals
        |> List.tryFind (fun p ->
            let n = Map.tryFind p.Id st.Vals |> Option.defaultValue [] |> List.length
            n < p.MaxValues)

    // The full name a typed long name stands for. With `Command.inferLongArgs`, a prefix of one option (or of
    // several spellings of it) is that option; a prefix of several options is ambiguous. A whole name always
    // wins, and a name that matches nothing is returned as typed.
    let private resolveLong (ctx: Ctx) (name: string) : Result<string, string list> =
        if not ctx.Cmd.InferLongArgs || name = "" || (findLong ctx name).IsSome || (findNegated ctx name).IsSome then
            Ok name
        else
            let spellings =
                // Only what help shows can be abbreviated: hidden args and hidden aliases need their whole name.
                (ctx.AllArgs @ ctx.Builtin)
                |> List.filter (fun a -> not (Arg.hiddenEverywhere a))
                |> List.collect (fun a ->
                    let names = Option.toList a.Long @ a.Aliases
                    (names |> List.map (fun n -> n, (a.Id, false)))
                    @ (if a.Negatable then names |> List.map (fun n -> "no-" + n, (a.Id, true)) else []))
                |> List.filter (fun (n, _) -> n.StartsWith name)
            match spellings |> List.map snd |> List.distinct with
            | [] -> Ok name
            | [ _ ] -> Ok(fst spellings.Head)
            | _ -> Error(spellings |> List.map (fun (n, _) -> "--" + n))

    let private isKnownFlag (ctx: Ctx) (tok: string) =
        if tok.StartsWith "--" then
            let body = tok.Substring 2
            let name = (match body.IndexOf '=' with | -1 -> body | i -> body.Substring(0, i))
            match resolveLong ctx name with
            | Error _ -> true
            | Ok name -> (findLong ctx name).IsSome || (findNegated ctx name).IsSome
        else
            (findShort ctx tok.[1]).IsSome

    // A dash-leading token that the next positional claims via allowHyphenValues.
    let private hyphenPositional (ctx: Ctx) (st: State) (tok: string) =
        looksLikeFlag tok
        && (match nextSlot ctx st with
            | Some p -> p.AllowHyphenValues && (p.TrailingVarArg || not (isKnownFlag ctx tok))
            | None -> false)

    // ---- Stage: environment fallbacks, config values and defaults ----

    let private finalize (ctx: Ctx) (st: State) : Result<State, ParseError> =
        // environment fallbacks, then defaults. Invalid env values are errors.
        let envErr (a: Arg) (name: string) (v: string) (reason: string) =
            Error(InvalidValue(argDisplayName a, v, ctx.Msgs.WhyFromEnv name reason, None, (ctx.Usage())))
        let applyEnv (st: State) (a: Arg) : Result<State, ParseError> =
            if Map.containsKey a.Id st.Vals || Map.containsKey a.Id st.Src || st.Overridden.Contains a.Id then Ok st
            else
                match a.Env with
                | None -> Ok st
                | Some name ->
                    match ctx.Env name with
                    | Some v when v <> "" ->
                        let st =
                            match a.Deprecated with
                            | Some d ->
                                warn st DeprecatedArg (ctx.Msgs.SubjectEnvArgument (argDisplayName a) name) d
                            | None -> st
                        // Flag-action args interpret the env value as a boolean
                        // (Value.bool semantics) instead of storing the raw string.
                        // SetTrue: truthy -> "true"; falsy -> "false".
                        // SetFalse (clap semantic: truthy env means the flag is
                        // "present"): truthy -> "false"; falsy -> nothing stored.
                        // Count: a numeric env value N is stored as the count N.
                        let set (x: string) =
                            Ok
                                { st with
                                    Vals = Map.add a.Id [ x ] st.Vals
                                    Src = Map.add a.Id EnvVar st.Src }
                        match a.Action with
                        | SetTrue ->
                            match Value.bool v with
                            | Ok true -> set "true"
                            | Ok false -> set "false"
                            | Error _ -> envErr a name v ctx.Msgs.WhyExpectedBool
                        | SetFalse ->
                            match Value.bool v with
                            | Ok true -> set "false"
                            | Ok false -> Ok st
                            | Error _ -> envErr a name v ctx.Msgs.WhyExpectedBool
                        | Count ->
                            match System.Int32.TryParse v with
                            | true, _ -> set v
                            | _ -> envErr a name v ctx.Msgs.WhyExpectedNumber
                        | _ ->
                            match addValue ctx st a EnvVar (-1) v with
                            | Ok s -> Ok s
                            | Error(InvalidValue(n, bv, reason, sug, u)) ->
                                Error(InvalidValue(n, bv, ctx.Msgs.WhyFromEnv name reason, sug, u))
                            | Error e -> Error e
                    | _ -> Ok st
        // Applies `apply` to every arg. Collecting, an error is recorded and the next arg is tried.
        let foldArgs (apply: State -> Arg -> Result<State, ParseError>) (st: State) : Result<State, ParseError> =
            ctx.AllArgs
            |> List.fold
                (fun acc a ->
                    match acc with
                    | Error e -> Error e
                    | Ok st ->
                        match apply st a with
                        | Error e when ctx.Mode = Collect -> Ok { st with Errors = st.Errors @ [ e ] }
                        | r -> r)
                (Ok st)
        let withEnv = foldArgs applyEnv st
        // Config values come under the environment and over the defaults. Like env values they are checked
        // by the arg's parser, possible values and validator, and an error names the origin and the key.
        let applyConfig (st: State) (a: Arg) : Result<State, ParseError> =
            if ctx.Config.Entries.IsEmpty
               || Map.containsKey a.Id st.Vals
               || Map.containsKey a.Id st.Src
               || st.Overridden.Contains a.Id then
                Ok st
            else
                let isInherited = ctx.Inherited |> List.exists (fun g -> g.Id = a.Id)
                let found =
                    Config.candidateKeys ctx.Section isInherited a
                    |> List.tryPick (fun k -> Config.tryFind k ctx.Config |> Option.map (fun e -> k, e))
                match found with
                | None -> Ok st
                | Some(key, entry) ->
                    let src = Config entry.Origin
                    let why (reason: string) = ctx.Msgs.WhyFromConfig entry.Origin key reason
                    let fail (v: string) (reason: string) =
                        Error(InvalidValue(argDisplayName a, v, why reason, None, (ctx.Usage())))
                    let set (x: string) =
                        Ok
                            { st with
                                Vals = Map.add a.Id [ x ] st.Vals
                                Src = Map.add a.Id src st.Src }
                    let joined = String.concat ", " entry.Values
                    match a.Action, entry.Values with
                    | _, [] -> Ok st
                    | (SetTrue | SetFalse | Count), (_ :: _ :: _) -> fail joined ctx.Msgs.WhyExpectedSingle
                    | SetTrue, [ v ] ->
                        match Value.bool v with
                        | Ok true -> set "true"
                        | Ok false -> set "false"
                        | Error _ -> fail v ctx.Msgs.WhyExpectedBool
                    | SetFalse, [ v ] ->
                        match Value.bool v with
                        | Ok true -> set "false"
                        | Ok false -> Ok st
                        | Error _ -> fail v ctx.Msgs.WhyExpectedBool
                    | Count, [ v ] ->
                        match System.Int32.TryParse v with
                        | true, _ -> set v
                        | _ -> fail v ctx.Msgs.WhyExpectedNumber
                    | _, values ->
                        let isList = a.Action = Append || a.MaxValues > 1
                        if not isList && values.Length > 1 then
                            fail joined ctx.Msgs.WhyExpectedSingle
                        else
                            let resolved =
                                values
                                |> List.collect (splitRaw a)
                                |> List.fold
                                    (fun acc v ->
                                        match acc with
                                        | Error e -> Error e
                                        | Ok xs ->
                                            match Arg.resolveValueWith ctx.Msgs a v with
                                            | Ok r -> Ok(xs @ [ r ])
                                            | Error reason ->
                                                Error(
                                                    InvalidValue(argDisplayName a, v, why reason, suggestValue a v, (ctx.Usage()))
                                                ))
                                    (Ok [])
                            resolved
                            |> Result.map (fun xs ->
                                { st with
                                    Vals = Map.add a.Id xs st.Vals
                                    Src = Map.add a.Id src st.Src })
        let withConfig = withEnv |> Result.bind (foldArgs applyConfig)
        // Defaults go through the same possible-values and validator checks as command-line values.
        let applyDefault (st: State) (a: Arg) : Result<State, ParseError> =
            // the first matching `defaultValueIf` rule wins over `defaultValue`
            let chosen =
                if Map.containsKey a.Id st.Vals then
                    None
                else
                    a.DefaultIf
                    |> List.tryPick (fun (id, value, d) ->
                        match value with
                        | Some v -> if hasValue ctx st id v then Some d else None
                        | None -> if present ctx st id then Some d else None)
                    |> Option.orElseWith (fun () -> Arg.defaultOf a)
            match chosen with
            | Some d when not (Map.containsKey a.Id st.Vals) ->
                let bad =
                    splitRaw a d
                    |> List.tryPick (fun v ->
                        match Arg.checkValueWith ctx.Msgs a v with
                        | Error e -> Some(InvalidValue(argDisplayName a, v, ctx.Msgs.WhyDefault e, suggestValue a v, (ctx.Usage())))
                        | Ok() -> None)
                match bad with
                | Some e -> Error e
                | None ->
                    // stored as the canonical names, like values from the command line
                    let canonical =
                        splitRaw a d |> List.map (fun v -> Arg.resolveValueWith ctx.Msgs a v |> Result.defaultValue v)
                    Ok
                        { st with
                            Vals = Map.add a.Id canonical st.Vals
                            Src = Map.add a.Id DefaultValue st.Src }
            | _ -> Ok st
        withConfig |> Result.bind (foldArgs applyDefault)

    // ---- Stage: required args, conflicts and other checks ----

    let private validate (ctx: Ctx) (st: State) : Result<State, ParseError> =
        let isPresent = present ctx st
        // a subcommand was given and this command opted out of requiring its own args then
        // (the built-in completion subcommand always does, so `tool completion bash` works with required root args)
        let describing = ctx.Section.IsEmpty && ctx.Opts.Plugin.IsSome && isPresent PluginHost.describeFlag
        let negated =
            describing
            || st.Sub.IsSome
            && (ctx.Cmd.SubcommandNegatesRequired
                || (ctx.Section.IsEmpty
                    && (match ctx.Opts.Completion, st.Sub with
                        | Some o, Some(n, _) -> n = o.Name
                        | _ -> false)))
        let nameOf id =
            match ctx.AllArgs |> List.tryFind (fun a -> a.Id = id) with
            | Some a -> argDisplayName a
            | None -> id
        let missing =
            ctx.AllArgs
            |> List.filter (fun a ->
                not negated
                && (a.Required || not a.RequiredUnless.IsEmpty)
                && not (isPresent a.Id)
                && not (Map.containsKey a.Id st.Vals)
                && not (expand ctx a.RequiredUnless |> List.exists isPresent))
            |> List.map argDisplayName
        let groups = ArgGroup.all ctx.Cmd
        let groupErr =
            groups
            |> List.tryPick (fun g ->
                let n = g.Members |> List.filter isPresent |> List.length
                if g.GroupRequired && n = 0 && not negated then Some(GroupRequired(g.GroupId, (ctx.Usage())))
                elif not g.Multiple && n > 1 then Some(GroupConflict(g.GroupId, (ctx.Usage())))
                else None)
        let conflict =
            ctx.AllArgs
            |> List.filter (fun a -> isPresent a.Id)
            |> List.tryPick (fun a ->
                expand ctx a.ConflictsWith
                |> List.tryFind (fun o -> o <> a.Id && isPresent o)
                |> Option.map (fun o -> ArgumentConflict(argDisplayName a, nameOf o, (ctx.Usage()))))
        let requiresErr =
            ctx.AllArgs
            |> List.filter (fun a -> isPresent a.Id)
            |> List.tryPick (fun a ->
                a.Requires
                |> List.tryPick (fun r ->
                    if expand ctx [ r ] |> List.exists isPresent then None
                    else Some(MissingRequiredBy(argDisplayName a, nameOf r, (ctx.Usage())))))
        let bare id =
            match ctx.AllArgs |> List.tryFind (fun a -> a.Id = id) with
            | Some a when a.Index.IsNone ->
                (match a.Long, a.Short with
                 | Some l, _ -> "--" + l
                 | None, Some c -> "-" + string c
                 | None, None -> id)
            | Some a -> argDisplayName a
            | None -> id
        let given (a: Arg) = isPresent a.Id || Map.containsKey a.Id st.Vals
        let eqText (pairs: (string * string) list) =
            ctx.Msgs.WhyIs(pairs |> List.map (fun (id, v) -> bare id, v))
        let listText (ids: string list) = ctx.Msgs.WhyGiven(ids |> List.map bare)
        // a conditionally required arg that is missing, with the reason it is required
        let requiredIf =
            if negated then
                None
            else
                ctx.AllArgs
                |> List.filter (fun a -> not (given a))
                |> List.tryPick (fun a ->
                    let byEq =
                        a.RequiredIfEq
                        |> List.tryFind (fun pairs -> pairs |> List.forall (fun (id, v) -> hasValue ctx st id v))
                        |> Option.map (fun pairs -> ctx.Msgs.WhyRequiredWhen(eqText pairs))
                    let byUnless =
                        if not a.RequiredUnlessAll.IsEmpty
                           && not (a.RequiredUnlessAll |> List.forall (fun id -> expand ctx [ id ] |> List.exists isPresent)) then
                            Some(ctx.Msgs.WhyRequiredUnless(listText a.RequiredUnlessAll))
                        else
                            None
                    Option.orElse byUnless byEq
                    |> Option.map (fun r -> MissingRequiredIf(argDisplayName a, r, (ctx.Usage()))))
        // an arg whose value requires another arg that is missing
        let requiresIfErr =
            ctx.AllArgs
            |> List.tryPick (fun a ->
                a.RequiresIf
                |> List.tryPick (fun (v, id) ->
                    if hasValue ctx st a.Id v && not (expand ctx [ id ] |> List.exists isPresent) then
                        Some(MissingRequiredIf(nameOf id, ctx.Msgs.WhyRequiredWhen(eqText [ a.Id, v ]), (ctx.Usage())))
                    else
                        None))
        let tooFew =
            ctx.Positionals
            |> List.tryPick (fun a ->
                match Map.tryFind a.Id st.Vals, Map.tryFind a.Id st.Src with
                | Some vs, Some CommandLine when not vs.IsEmpty && vs.Length < a.MinValues ->
                    Some(TooFewValues(argDisplayName a, (ctx.Usage())))
                | _ -> None)
        // An exclusive arg given on the command line must be alone (globals do not count); then nothing
        // else is enforced.
        let usedOnCommandLine (a: Arg) = Map.tryFind a.Id st.Src = Some CommandLine
        let exclusiveUsed = ctx.AllArgs |> List.tryFind (fun a -> a.Exclusive && usedOnCommandLine a)
        let exclusiveErr =
            exclusiveUsed
            |> Option.bind (fun ex ->
                let others =
                    ctx.AllArgs
                    |> List.exists (fun a ->
                        a.Id <> ex.Id && not a.Global && not (ctx.Inherited |> List.exists (fun g -> g.Id = a.Id)) && usedOnCommandLine a)
                if others || st.Sub.IsSome then Some(ExclusiveConflict(argDisplayName ex, (ctx.Usage()))) else None)
        // `Command.argsConflictWithSubcommands`: an arg typed for this command cannot go with a subcommand
        // (globals, environment and default values do not count).
        let subConflict =
            match ctx.Cmd.ArgsConflictWithSubcommands, st.Sub with
            | true, Some(subName, _) ->
                ctx.Cmd.Args
                |> List.filter (fun a -> not a.Global)
                |> List.tryPick (fun a ->
                    if usedOnCommandLine a then Some(ArgumentConflict(argDisplayName a, subName, (ctx.Usage()))) else None)
            | _ -> None
        // Every problem in the order they are reported; the first is the error of a normal parse.
        let problems =
            if exclusiveErr.IsSome then [ exclusiveErr.Value ]
            elif exclusiveUsed.IsSome then []
            else
                (if missing.IsEmpty then [] else [ MissingRequired(missing, (ctx.Usage())) ])
                @ Option.toList requiredIf
                @ Option.toList tooFew
                @ Option.toList groupErr
                @ Option.toList conflict
                @ Option.toList subConflict
                @ Option.toList requiresErr
                @ Option.toList requiresIfErr
                @ (if ctx.Cmd.SubcommandRequired && st.Sub.IsNone && not describing then [ MissingSubcommand (ctx.Usage()) ] else [])
        match problems with
        | [] -> Ok st
        | first :: _ when ctx.Mode <> Collect -> Error first
        | all -> Ok { st with Errors = st.Errors @ all }


    // ---- One command level, and the token loop it runs (a `let rec` group: a subcommand is parsed by `parseLevel` again) ----

    /// Parse the words of one command and, through the token loop, of the subcommands it reaches: the token loop,
    /// then (unless lenient) the default subcommand, the environment, config and defaults (`finalize`) and the
    /// checks (`validate`). The problems collected (`Collect` only) come back with the matches.
    let rec private parseLevel
        (env: string -> string option)
        (config: Config)
        (opts: AppOptions)
        (section: string list)
        (path: string)
        (cmd: Command)
        (globals: Arg list)
        (given: Map<string, string list>)
        (mode: Mode)
        (offset: int)
        (argv: string list)
        : Result<Matches * ParseError list, ParseError> =
        // A passthrough (`Command.passthrough`) reads nothing: every word after its name is kept as it was typed.
        if cmd.Passthrough then
            Ok({ Matches.empty cmd.Name with External = argv }, [])
        else
            let ctx = { contextOf env config opts section path cmd globals mode offset argv with Given = given }
            if cmd.ArgRequiredElseHelp && argv.IsEmpty && mode <> Lenient then
                Error(helpFor ctx false)
            else
                let init =
                    { Vals = Map.empty
                      Occ = Map.empty
                      Src = Map.empty
                      Sub = None
                      ForcePositional = false
                      Overridden = Set.empty
                      Warnings = []
                      Errors = [] }
                // Nothing named a subcommand: the default one runs with no arguments of its own.
                let withDefault (st: State) : Result<State, ParseError> =
                    match ctx.DefaultSub with
                    | Some sub when st.Sub.IsNone && mode <> Lenient -> intoDefault ctx st sub []
                    | _ -> Ok st
                // Globals typed above and not again here keep the value typed above, before env, config and defaults.
                let inheritGiven (st: State) : State =
                    ctx.Inherited
                    |> List.fold
                        (fun (st: State) a ->
                            match Map.tryFind a.Id ctx.Given with
                            | Some values when Map.tryFind a.Id st.Src <> Some CommandLine ->
                                { st with
                                    Vals = Map.add a.Id values st.Vals
                                    Src = Map.add a.Id CommandLine st.Src }
                            | _ -> st)
                        st
                match loop ctx init argv |> Result.bind withDefault |> Result.map inheritGiven with
                | Error e -> Error e
                | Ok st ->
                    match (if mode = Lenient then Ok(finalize ctx st |> Result.defaultValue st) else finalize ctx st |> Result.bind (validate ctx)) with
                    | Error e -> Error e
                    | Ok st ->
                        Ok(
                            { CommandName = cmd.Name
                              Values = st.Vals
                              Occurrences = st.Occ
                              Sources = st.Src
                              Sub = st.Sub
                              External = []
                              Warnings = st.Warnings @ (match st.Sub with Some(_, sm) -> sm.Warnings | None -> []) },
                            st.Errors
                        )

    // ---- The token loop ----

    and private loopStep (ctx: Ctx) (st: State) (tokens: string list) : Result<State, ParseError> =
        match tokens with
        | [] -> Ok st
        | tok :: rest when (match ctx.Trailing with
                            | Some p -> Map.containsKey p.Id st.Vals
                            | None -> false) ->
            let p = ctx.Trailing.Value
            let n = Map.tryFind p.Id st.Vals |> Option.defaultValue [] |> List.length
            if n >= p.MaxValues then
                Error(UnknownArgument(tok, None, None, (ctx.Usage())))
            else
                match addValue ctx (noteArg ctx st p (argDisplayName p)) p CommandLine (idxOf ctx (tok :: rest)) tok with
                | Ok st -> loop ctx st rest
                | Error e -> Error e
        // `-?` and `/?` as whole words (`Command.windowsHelp`); never inside a cluster.
        | tok :: _ when not st.ForcePositional && ctx.Cmd.WindowsHelp && ctx.Cmd.HelpFlag && (tok = "-?" || tok = "/?") ->
            Error(helpFor ctx false)
        | tok :: rest when not st.ForcePositional && hyphenPositional ctx st tok && tok <> "--" ->
            handlePositional ctx st tok rest
        // An option the command does not know belongs to the default subcommand, if there is one.
        | tok :: rest when ctx.DefaultSub.IsSome && st.Sub.IsNone && not st.ForcePositional && tok <> "--" && looksLikeFlag tok && not (isKnownFlag ctx tok) ->
            intoDefault ctx st ctx.DefaultSub.Value (tok :: rest)
        | "--" :: rest when not st.ForcePositional -> loop ctx { st with ForcePositional = true } rest
        | tok :: rest when not st.ForcePositional && tok.StartsWith "--" ->
            let body = tok.Substring 2
            let name, inline' =
                match body.IndexOf '=' with
                | -1 -> body, None
                | i -> body.Substring(0, i), Some(body.Substring(i + 1))
            match resolveLong ctx name with
            | Error candidates -> Error(AmbiguousArgument("--" + name, candidates, (ctx.Usage())))
            | Ok name ->
            match findLong ctx name with
            | None ->
                match findNegated ctx name with
                | Some a ->
                    match inline' with
                    | Some v -> Error(TooManyValues("--" + name, v, (ctx.Usage())))
                    | None -> loop ctx (applyNegated (noteArg ctx st a ("--" + name)) a) rest
                | None ->
                    let negated =
                        ctx.AllArgs
                        |> List.filter (fun a -> a.Negatable)
                        |> List.collect (fun a -> Option.toList a.Long @ a.Aliases)
                        |> List.map (fun l -> "no-" + l)
                    let candidates = ((ctx.AllArgs @ ctx.Builtin) |> List.choose (fun a -> a.Long)) @ negated
                    Error(UnknownArgument("--" + name, suggest name candidates |> Option.map (fun s -> "--" + s), None, (ctx.Usage())))
            | Some a -> handleOption ctx (noteArg ctx st a ("--" + name)) a ("--" + name) inline' rest (name = "help")
        | tok :: rest when not st.ForcePositional && looksLikeFlag tok ->
            handleShort ctx st tok (tok.Substring 1) rest
        | tok :: rest -> handlePositional ctx st tok rest

    and private handleOption (ctx: Ctx) st (a: Arg) (used: string) inline' rest isLongHelp =
        match a.Action with
        | Help -> Error(helpFor ctx isLongHelp)
        | Version -> Error(DisplayVersion(Help.longVersionText ctx.Path ctx.Cmd))
        | SetTrue
        | SetFalse
        | Count ->
            match inline' with
            | Some _ -> Error(TooManyValues(argDisplayName a, defaultArg inline' "", (ctx.Usage())))
            | None -> loop ctx (applyFlag (applyOverrides ctx st a) a) rest
        | _ ->
            match consumeValues ctx (applyOverrides ctx st a) a used inline' rest with
            | Ok(st, rest) -> loop ctx st rest
            | Error e -> Error e

    and private handleShort (ctx: Ctx) st (tok: string) (cluster: string) rest =
        match cluster with
        | "" -> loop ctx st rest
        | _ ->
            let c = cluster.[0]
            match findShort ctx c with
            | None ->
                // `-verbose` for `--verbose`: a similar long name to suggest when the token is longer than one flag.
                let suggestion =
                    if tok.Length > 2 then
                        suggest (tok.Substring 1) ((ctx.AllArgs @ ctx.Builtin) |> List.collect (fun a -> a.Long :: (a.Aliases |> List.map Some) |> List.choose id))
                        |> Option.map (fun s -> "--" + s)
                    else
                        None
                let flag = "-" + string c
                // A positional could take it as a value, after `--`.
                let tip =
                    if (nextSlot ctx st).IsSome then Some(ctx.Msgs.TipPassAsValue flag) else None
                Error(UnknownArgument(flag, suggestion, tip, (ctx.Usage())))
            | Some a ->
                let st = noteArg ctx st a ("-" + string c)
                let tail = cluster.Substring 1
                match a.Action with
                | Help -> Error(helpFor ctx false)
                | Version -> Error(DisplayVersion(Help.versionText ctx.Path ctx.Cmd))
                | SetTrue
                | SetFalse
                | Count -> handleShort ctx (applyFlag (applyOverrides ctx st a) a) tok tail rest
                | _ ->
                    let used = "-" + string c
                    let inline' =
                        if tail = "" then None
                        elif tail.[0] = '=' then Some(tail.Substring 1)
                        else Some tail
                    match inline' with
                    | Some _ when a.RequireEquals && tail.[0] <> '=' ->
                        Error(RequiresEquals(used, used + "=" + tail, (ctx.Usage())))
                    | _ ->
                        match consumeValues ctx (applyOverrides ctx st a) a used inline' rest with
                        | Ok(st, rest) -> loop ctx st rest
                        | Error e -> Error e

    and private handlePositional (ctx: Ctx) st tok rest =
        // A prefix is only read as a subcommand when no positional is waiting for the word.
        let resolved =
            if st.ForcePositional then Ok None
            elif ctx.Cmd.InferSubcommands && (nextSlot ctx st).IsSome then Ok(findSub ctx tok |> Option.map (fun s -> s, tok))
            else resolveSubIn ctx.Cmd tok
        match resolved with
        | Error names -> Error(AmbiguousSubcommand(tok, names, (ctx.Usage())))
        | Ok found ->
        match found |> Option.map fst with
        | Some sub ->
            let st = noteSub ctx st sub (snd found.Value)
            enterSub ctx st sub (idxOf ctx rest) rest
        | None when tok = "help" && not st.ForcePositional && not ctx.Cmd.DisableHelpSubcommand && not ctx.Cmd.Subcommands.IsEmpty && (ctx.Positionals |> List.forall (fun p -> Map.containsKey p.Id st.Vals)) ->
            // `help a b c` shows the help of `a b c`, walking one subcommand level per name. `gl` is the set of
            // global args visible to `c`; a subcommand sees the ones `c` inherits plus `c`'s own globals.
            let rec descend (c: Command) (p: string) (gl: Arg list) (names: string list) =
                match names with
                | [] -> Error(DisplayHelp(Help.request ctx.Msgs true p c gl))
                | name :: more ->
                    match resolveSubIn c name with
                    | Error names ->
                        Error(AmbiguousSubcommand(name, names, Help.errorUsage ctx.Msgs p c gl))
                    | Ok(Some(sub, _)) ->
                        let forSub =
                            if sub.Passthrough then
                                []
                            else
                                (gl |> List.filter (fun g -> not (c.Args |> List.exists (fun a -> a.Id = g.Id))))
                                @ (c.Args |> List.filter (fun a -> a.Global))
                        descend (Help.inheritFrom c sub) (p + " " + sub.Name) forSub more
                    | Ok None ->
                        Error(
                            UnknownSubcommand(
                                name,
                                suggest name (c.Subcommands |> List.map (fun s -> s.Name)),
                                Help.errorUsage ctx.Msgs p c gl
                            )
                        )
            match rest with
            | [] -> Error(helpFor ctx true)
            | _ -> descend ctx.Cmd ctx.Path ctx.Inherited rest
        | None ->
            let slot =
                ctx.Positionals
                |> List.tryFind (fun p ->
                    let n = Map.tryFind p.Id st.Vals |> Option.defaultValue [] |> List.length
                    n < p.MaxValues)
            match slot with
            | Some p ->
                match addValue ctx (noteArg ctx st p (argDisplayName p)) p CommandLine (idxOf ctx (tok :: rest)) tok with
                // `Command.stopAtFirstPositional`: from the first positional on, options are values too.
                | Ok st -> loop ctx (if ctx.Cmd.StopAtFirstPositional then { st with ForcePositional = true } else st) rest
                | Error e -> Error e
            | None ->
                if ctx.DefaultSub.IsSome && st.Sub.IsNone && (ctx.DefaultSub.Value.Args |> List.exists (fun a -> a.Index.IsSome)) then
                    // A positional nobody here takes belongs to the default subcommand, when it takes positionals.
                    intoDefault ctx st ctx.DefaultSub.Value (tok :: rest)
                elif ctx.Cmd.AllowExternalSubcommands then
                    let m = { Matches.empty tok with External = rest }
                    Ok { st with Sub = Some(tok, m) }
                elif not ctx.Cmd.Subcommands.IsEmpty && ctx.Positionals.IsEmpty then
                    Error(UnknownSubcommand(tok, suggest tok (ctx.Cmd.Subcommands |> List.map (fun s -> s.Name)), (ctx.Usage())))
                else
                    Error(UnknownArgument(tok, None, None, (ctx.Usage())))

    // Lenient parsing (for completions) skips a token that fails and goes on with the state before it.
    and private loop (ctx: Ctx) (st: State) (tokens: string list) : Result<State, ParseError> =
        match loopStep ctx st tokens with
        // Collecting: remember the error and go on after the word (and the value it was reading).
        // Help and version still stop at once.
        | Error e when ctx.Mode = Collect && not tokens.IsEmpty && not (isDisplay e) ->
            loop ctx { st with Errors = st.Errors @ [ e ] } (tokens |> List.skip (skipCount ctx tokens e))
        | Error _ when ctx.Mode = Lenient && not tokens.IsEmpty -> loop ctx st tokens.Tail
        | r -> r

    // How many words a failed step used up: an option with a bad value takes its value word along, so the
    // value is not then read as a positional.
    and private skipCount (ctx: Ctx) (tokens: string list) (e: ParseError) : int =
        match tokens, e with
        | tok :: next :: _, InvalidValue _ when not (looksLikeFlag next) && not (tok.Contains "=") ->
            let opt =
                if tok.StartsWith "--" then findLong ctx (tok.Substring 2)
                elif tok.Length = 2 && tok.[0] = '-' then findShort ctx tok.[1]
                else None
            match opt with
            | Some a when Arg.takesValue a && a.Index.IsNone -> 2
            | _ -> 1
        | _ -> 1

    // Hand the rest of the command line (from `tokens`) to the default subcommand, as if its name had been typed.
    and private intoDefault (ctx: Ctx) (st: State) (sub: Command) (tokens: string list) : Result<State, ParseError> =
        // A synthetic leading `--` takes the place of the word before the first real one.
        let subOffset = idxOf ctx tokens - (if st.ForcePositional then 1 else 0)
        let tokens = if st.ForcePositional then "--" :: tokens else tokens
        enterSub ctx st sub subOffset tokens

    // Parse the words of a subcommand and keep its matches (and the problems it collected) in the state.
    and private enterSub (ctx: Ctx) (st: State) (sub: Command) (offset: int) (tokens: string list) : Result<State, ParseError> =
        // The globals the subcommand inherits that were typed so far: here, or (when not redefined here) above.
        let given =
            ctx.ChildGlobals
            |> List.choose (fun g ->
                match Map.tryFind g.Id st.Src, Map.tryFind g.Id st.Vals with
                | Some CommandLine, Some values -> Some(g.Id, values)
                | _ when ctx.Inherited |> List.exists (fun i -> i.Id = g.Id) -> Map.tryFind g.Id ctx.Given |> Option.map (fun v -> g.Id, v)
                | _ -> None)
            |> Map.ofList
        match parseLevel ctx.Env ctx.Config ctx.Opts (ctx.Section @ [ sub.Name ]) (ctx.Path + " " + sub.Name) (Help.inheritFrom ctx.Cmd sub) ctx.ChildGlobals given ctx.Mode offset tokens with
        | Ok(m, errors) -> Ok { st with Sub = Some(sub.Name, m); Errors = st.Errors @ errors }
        | Error e -> Error e

    /// Parse `argv` for `cmd` (see `parseLenient` for the mode used by completions).
    let parseCommand
        (env: string -> string option)
        (opts: AppOptions)
        (path: string)
        (cmd: Command)
        (globals: Arg list)
        (argv: string list)
        : Result<Matches, ParseError> =
        parseLevel env Config.empty opts [] path cmd globals Map.empty Strict 0 argv |> Result.map fst

    /// Like `parseCommand`, with config values layered under the environment (`config`) and `section` the
    /// subcommand names `cmd` sits under (`[]` for the root).
    let parseCommandWithConfig
        (env: string -> string option)
        (config: Config)
        (opts: AppOptions)
        (path: string)
        (cmd: Command)
        (globals: Arg list)
        (argv: string list)
        : Result<Matches, ParseError> =
        parseLevel env config opts [] path cmd globals Map.empty Strict 0 argv |> Result.map fst

    /// Parse `argv`, carrying on after an error to find the rest: every unknown or invalid word, and every failed
    /// check of a command (missing required args, conflicts, ...), for the command and its subcommands. Help,
    /// version and completion requests still end the parse at once (`Error`). Otherwise the result is the
    /// `Matches` built from what did parse, with the errors in the order found (none: a normal success).
    /// `Command.validate` validators are not run here.
    let parseCommandCollect
        (env: string -> string option)
        (config: Config)
        (opts: AppOptions)
        (path: string)
        (cmd: Command)
        (globals: Arg list)
        (argv: string list)
        : Result<Matches * ParseError list, ParseError> =
        parseLevel env config opts [] path cmd globals Map.empty Collect 0 argv

    /// A best-effort parse of `argv` that never fails, for completions: a word that does not parse is skipped, and
    /// required args, relationships and validators are not checked. Env values and defaults are applied.
    let parseLenient (env: string -> string option) (opts: AppOptions) (cmd: Command) (argv: string list) : Matches =
        match parseLevel env Config.empty opts [] cmd.Name cmd [] Map.empty Lenient 0 argv with
        | Ok(m, _) -> m
        | Error _ -> Matches.empty cmd.Name

    /// Run the validators of `cmd` and of the subcommands that matched, outermost first. The first failure
    /// is a `Custom` error carrying the usage of the command that owns the validator.
    let rec runValidators (opts: AppOptions) (path: string) (cmd: Command) (globals: Arg list) (m: Matches) : Result<unit, ParseError> =
        let inherited = globals |> List.filter (fun g -> not (cmd.Args |> List.exists (fun a -> a.Id = g.Id)))
        let own =
            if cmd.Validators.IsEmpty then
                None
            else
                // Built only when an error is raised: a successful parse never computes usage.
                let usage () = Help.errorUsage (defaultArg opts.Messages Messages.english) path cmd inherited
                cmd.Validators
                |> List.tryPick (fun v ->
                    match v m with
                    | Error msg -> Some(Custom(msg, None, (usage ())))
                    | Ok() -> None)
        match own with
        | Some e -> Error e
        | None ->
            match m.Sub with
            | Some(name, sm) ->
                match cmd.Subcommands |> List.tryFind (fun s -> s.Name = name) with
                | Some sub ->
                    let childGlobals = inherited @ (cmd.Args |> List.filter (fun a -> a.Global))
                    runValidators opts (path + " " + sub.Name) (Help.inheritFrom cmd sub) childGlobals sm
                | None -> Ok()
            | None -> Ok()
