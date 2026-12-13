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
            (c.Args |> List.filter (fun a -> a.Id = "") |> List.map (fun _ -> c.Name + ": an arg has an empty id"))
            @ (dups ids |> List.map (fun d -> c.Name + ": duplicate arg id '" + d + "'"))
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

    /// The problems of a program: the settings it has, then its command tree.
    let ofApp (app: App) : string list =
        let c = app.Command
        let o = app.Options
        // `App.plugin` owns `--flap-describe`.
        let describeClash =
            if o.Plugin.IsSome && (c.Args |> List.filter (fun a -> a.Id = PluginHost.describeFlag || List.contains PluginHost.describeFlag (Arg.longNames a)) |> List.length) > 1 then
                [ c.Name + ": '--" + PluginHost.describeFlag + "' is reserved for App.plugin, which adds it; rename the arg that uses it" ]
            else
                []
        let anyHostClash =
            match o.Plugin with
            | Some p when p.AnyHost && p.ForHost <> "" ->
                [ c.Name + ": App.pluginAnyHost (PluginOptions.anyHost) names no host, but the plugin also says it is for '" + p.ForHost + "'; use one or the other" ]
            | _ -> []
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
        let installerErrors =
            match o.HostPlugins with
            | None -> []
            | Some h ->
                (h.Installers |> List.filter (fun i -> i.Id = "") |> List.map (fun _ -> c.Name + ": an installer has an empty id"))
                @ (h.Installers
                   |> List.map (fun i -> i.Id)
                   |> List.filter (fun id -> id <> "")
                   |> List.countBy id
                   |> List.filter (fun (_, n) -> n > 1)
                   |> List.map (fun (id, _) -> c.Name + ": more than one installer has the id '" + id + "'"))
        let themeFlagErrors =
            match app.Look.ThemeFlag with
            | Some id when not (c.Args |> List.exists (fun a -> a.Id = id && (a.Long.IsSome || a.Short.IsSome))) ->
                [ c.Name + ": the theme flag '" + id + "' is not an option (an arg with a long or short name) of the root command" ]
            | _ -> []
        describeClash @ anyHostClash @ themeFlagErrors @ installerErrors @ responseFileErrors @ multicallErrors @ tree c @ envClashes
