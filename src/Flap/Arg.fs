namespace Flap

/// Builder functions for `Arg`, designed for piping.
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Arg =

    let create (id: string) : Arg =
        { Id = id
          Short = None
          Long = None
          Aliases = []
          HiddenAliases = []
          ShortAliases = []
          VisibleShortAliases = []
          HelpText = None
          LongHelp = None
          ValueName = None
          Action = Set
          Required = false
          Default = None
          Env = None
          NoEnv = false
          HideConfigKey = false
          ConfigKey = None
          NoConfig = false
          Index = None
          MinValues = 1
          MaxValues = 1
          Delimiter = None
          PossibleValues = []
          IgnoreCase = false
          HidePossibleValues = false
          HideDefaultValue = false
          HideEnv = false
          ValueParser = None
          Validator = None
          Hidden = false
          Deprecated = None
          DeprecatedAliases = []
          HideShortHelp = false
          HideLongHelp = false
          Global = false
          Requires = []
          ConflictsWith = []
          RequiredUnless = []
          RequiredIfEq = []
          RequiredUnlessAll = []
          RequiresIf = []
          DefaultIf = []
          Exclusive = false
          ReadsStdin = false
          DefaultFactory = None
          Group = []
          AllowHyphenValues = false
          TrailingVarArg = false
          Negatable = false
          OverridesWith = []
          DefaultMissing = None
          RequireEquals = false
          HelpHeading = None
          DisplayOrder = 0
          ValueHint = None
          Directive = Directive.none
          Completer = None }

    let short (c: char) (a: Arg) = { a with Short = Some c }
    let long (l: string) (a: Arg) = { a with Long = Some l }
    /// Another long name, shown in help (`-c, --colour, --color`) and offered by completions.
    let alias (l: string) (a: Arg) = { a with Aliases = a.Aliases @ [ l ] }
    /// Another long name that is accepted but left out of help, docs and completions (clap's `alias`).
    let hiddenAlias (l: string) (a: Arg) = { a with HiddenAliases = a.HiddenAliases @ [ l ] }
    /// Another short name, accepted but left out of help, docs and completions (clap's `short_alias`).
    let shortAlias (c: char) (a: Arg) = { a with ShortAliases = a.ShortAliases @ [ c ] }
    /// Another short name, shown in help (`-c, -k, --colour`) and offered by completions
    /// (clap's `visible_short_alias`).
    let visibleShortAlias (c: char) (a: Arg) = { a with VisibleShortAliases = a.VisibleShortAliases @ [ c ] }
    /// Every long name the parser accepts: the long name, then the visible and hidden aliases.
    let longNames (a: Arg) : string list = Option.toList a.Long @ a.Aliases @ a.HiddenAliases
    /// Every short name the parser accepts: the short name, then the visible and hidden short aliases.
    let shortNames (a: Arg) : char list = Option.toList a.Short @ a.VisibleShortAliases @ a.ShortAliases
    let help (h: string) (a: Arg) = { a with HelpText = Some h }

    /// Longer help shown by `--help` only; `-h` and shell completions show `help`. Separate paragraphs with a
    /// blank line. Without `help`, `-h` and completions show the first paragraph of this. Without `longHelp`,
    /// `--help` shows `help`. When any arg has long help, `--help` lists its args one per block, the
    /// description below the name with a blank line between args, like clap.
    let longHelp (h: string) (a: Arg) = { a with LongHelp = Some h }
    let valueName (n: string) (a: Arg) = { a with ValueName = Some n }
    let action (act: ArgAction) (a: Arg) = { a with Action = act }
    let required (a: Arg) = { a with Required = true }
    let defaultValue (v: string) (a: Arg) = { a with Default = Some v }

    /// A default given as a typed value, formatted once into the text the parser reads and help shows
    /// (`Arg.defaultTyped string 8080`). The text goes through the same checks as `defaultValue`, so
    /// `Command.check` reports a format that the arg's parser does not accept.
    let defaultTyped (format: 'T -> string) (v: 'T) (a: Arg) = { a with Default = Some(format v) }

    /// A default computed when it is needed: at parse time, and when help, docs or `Command.check` show it.
    /// It is called each time, so keep it cheap and give the same answer (`fun () -> Directory.GetCurrentDirectory()`).
    /// The text is checked like `defaultValue`, and `[default: ...]` shows it. Calling something that reads the
    /// outside world makes parsing depend on it: tests can pass a function that returns a fixed value.
    /// Use either this or `defaultValue`, not both (`Command.check` reports it).
    let defaultWith (f: unit -> string) (a: Arg) = { a with DefaultFactory = Some f }

    /// The default of the arg: `defaultValue`, else the result of `defaultWith`. It does not consider
    /// `defaultValueIf` rules.
    let defaultOf (a: Arg) : string option =
        match a.Default with
        | Some _ as d -> d
        | None -> a.DefaultFactory |> Option.map (fun f -> f ())

    /// Whether the arg has a `defaultValue` or `defaultWith` (without calling it).
    let hasDefault (a: Arg) : bool = a.Default.IsSome || a.DefaultFactory.IsSome
    let env (name: string) (a: Arg) = { a with Env = Some name }

    /// The arg gets no automatic environment variable from `App.envPrefix`. An explicit `Arg.env` still works.
    let noEnv (a: Arg) = { a with NoEnv = true }

    /// The key the arg is read from in config, relative to its command's section (`"server.port"` for
    /// `myapp serve` is `serve.server.port`). Without it the key is the long name, or the id. Positionals
    /// are only read from config when they have one. Keys ignore case and treat `_` and `-` alike.
    let configKey (key: string) (a: Arg) = { a with ConfigKey = Some key }

    /// Leave `[config: ..]` out of this arg's help (see `Command.showConfigKeys`).
    let hideConfigKey (a: Arg) = { a with HideConfigKey = true }

    /// Never read this arg from config (for `--config` itself, or args that must be typed each time).
    let noConfig (a: Arg) = { a with NoConfig = true }
    let helpHeading (h: string) (a: Arg) = { a with HelpHeading = Some h }

    /// Where the arg is listed in help among the args under its heading: lower numbers first, negative ones
    /// before the rest. Args with the same number keep the order they were added (or go alphabetically with
    /// `Command.sortHelp`). Default 0. Positionals are always listed by index; `-h` and `-V` stay last.
    let displayOrder (n: int) (a: Arg) = { a with DisplayOrder = n }
    /// Hint the kind of value (e.g. `FilePath`, `DirPath`) so shell completions can complete paths.
    let valueHint (h: ValueHint) (a: Arg) = { a with ValueHint = Some h }
    /// Tell shells how to treat this arg's candidates (fixed values, paths and runtime completers).
    let directive (d: Directive) (a: Arg) = { a with Directive = d }
    /// Don't add a space after a completed value (Bash, Zsh).
    let noSpace (a: Arg) = { a with Directive = { a.Directive with NoSpace = true } }
    /// Don't fall back to file names when there are no candidates (Bash; Zsh, Fish and PowerShell never do).
    let noFileFallback (a: Arg) = { a with Directive = { a.Directive with NoFileFallback = true } }
    /// Keep candidates in the given order (Bash 4.4+, Zsh, Fish, Nushell; PowerShell always does).
    let keepOrder (a: Arg) = { a with Directive = { a.Directive with KeepOrder = true } }

    /// Hide from `-h`, `--help` and shell completions.
    let hidden (a: Arg) = { a with Hidden = true }

    /// Still accept the arg, but warn when the command line or an environment variable uses it: `message` says
    /// why. Help marks it `[deprecated]` (add `hidden` to leave it out). The warning is in `Matches.warnings` and
    /// `Command.parse` / `run` print it to stderr.
    let deprecated (message: string) (a: Arg) : Arg =
        { a with Deprecated = Some { Message = message; Replacement = None } }

    /// Like `deprecated`, naming what to use instead (`--new`).
    let deprecatedWith (message: string) (replacement: string) (a: Arg) : Arg =
        { a with Deprecated = Some { Message = message; Replacement = Some replacement } }

    /// Accept `--name` as another spelling of this arg, but warn when it is used. The warning names the arg's
    /// own long name as the replacement.
    let deprecatedAlias (name: string) (message: string) (a: Arg) : Arg =
        { a with
            Aliases = a.Aliases @ [ name ]
            DeprecatedAliases =
                a.DeprecatedAliases
                @ [ name, { Message = message; Replacement = a.Long |> Option.map (fun l -> "--" + l) } ] }

    /// Leave the arg out of `-h` but keep it in `--help`: for advanced options a short summary can skip.
    /// It still parses and still completes. Combined with `hideLongHelp` it is the same as `hidden`.
    let hideShortHelp (a: Arg) = { a with HideShortHelp = true }

    /// Leave the arg out of `--help` but keep it in `-h`. It still parses and still completes.
    let hideLongHelp (a: Arg) = { a with HideLongHelp = true }

    /// Whether the arg is left out of the help for `-h` (`long` = false) or `--help` (`long` = true).
    let hiddenIn (long: bool) (a: Arg) : bool = a.Hidden || (if long then a.HideLongHelp else a.HideShortHelp)

    /// Whether the arg is left out of both `-h` and `--help`: it is also left out of shell completions and the
    /// `[OPTIONS]` marker of the usage line.
    let hiddenEverywhere (a: Arg) : bool = a.Hidden || (a.HideShortHelp && a.HideLongHelp)
    /// `global` is reserved in F#; propagates the arg to all subcommands.
    [<CompiledName "Global">]
    let global' (a: Arg) = { a with Global = true }

    /// `--config <FILE>`: the config file to read (id `config`). Global, so it works before or after a subcommand;
    /// never read from config itself; completes `.json`, `.yaml` and `.yml` files. Add it to the command and
    /// run it with `Command.parseWithConfigFiles`, which reads the file it names. With `App.envPrefix` it
    /// also reads `MYAPP_CONFIG`.
    let configFile : Arg =
        create "config"
        |> long "config"
        |> valueName "FILE"
        |> help "Read settings from this config file (JSON or YAML)"
        |> valueHint (FileWithExt [ "json"; "yaml"; "yml" ])
        |> global'
        |> noConfig
    let delimiter (c: char) (a: Arg) = { a with Delimiter = Some c }
    /// Restrict the arg to these values. Shortcut for `possibleValuesWith` with a plain `PossibleValue.create`
    /// for each name. Replaces any possible values set before.
    let possibleValues (vs: string list) (a: Arg) =
        { a with PossibleValues = vs |> List.map PossibleValue.create }

    /// Add one possible value, which can have a description, aliases or be hidden (see `PossibleValue`).
    let possibleValue (pv: PossibleValue) (a: Arg) = { a with PossibleValues = a.PossibleValues @ [ pv ] }

    /// Restrict the arg to these values. Replaces any possible values set before.
    let possibleValuesWith (pvs: PossibleValue list) (a: Arg) = { a with PossibleValues = pvs }

    /// Match possible values (names and aliases) regardless of case. The value stored in `Matches` is
    /// still the name as declared, whatever the user typed.
    let ignoreCase (a: Arg) = { a with IgnoreCase = true }

    /// Leave `[possible values: ..]` out of help (and the `Possible values:` list of `--help`).
    let hidePossibleValues (a: Arg) = { a with HidePossibleValues = true }

    /// Leave `[default: ..]` out of help.
    let hideDefaultValue (a: Arg) = { a with HideDefaultValue = true }

    /// Leave `[env: ..]` out of help.
    let hideEnv (a: Arg) = { a with HideEnv = true }
    let validate (f: string -> Result<unit, string>) (a: Arg) = { a with Validator = Some f }

    /// Check each value with a typed parser (e.g. `Value.int`) during parsing. A value that does not
    /// convert is a usage error (`InvalidValue`, exit code 2), like a value outside `possibleValues`.
    /// Runs before `validate`. Values are still stored as strings; use `Arg.typed` for typed access.
    let parser (p: string -> Result<'T, string>) (a: Arg) =
        { a with ValueParser = Some(fun s -> p s |> Result.map ignore) }

    /// Finish the arg as a typed handle: sets `parser p` and returns an `ArgKey<'T>` for
    /// `Command.argKey` and `Matches.get`. Put it last in the pipeline.
    let typed (p: string -> Result<'T, string>) (a: Arg) : ArgKey<'T> = { Arg = parser p a; Parse = p }

    /// Mark the arg as one whose value can be `-`, meaning standard input, for a parser of your own (the built-in
    /// `Value.Described.fileOrStdin` does it for you). `Command.check` reports a command where two args do.
    let readsStdin (a: Arg) = { a with ReadsStdin = true }

    let private withMeta (p: ValueParser<'T>) (a: Arg) =
        { a with
            ValueName = (match a.ValueName with None -> p.DefaultName | n -> n)
            ValueHint = (match a.ValueHint with None -> p.DefaultHint | h -> h)
            ReadsStdin = a.ReadsStdin || p.ReadsStdin }

    /// Like `parser`, for a `ValueParser`: also sets its value name and completion hint, unless the arg
    /// already has its own. Put `valueName` / `valueHint` before it, or after it to override.
    let parserWith (p: ValueParser<'T>) (a: Arg) = parser p.Run a |> withMeta p

    /// Like `typed`, for a `ValueParser`; see `parserWith`.
    let typedWith (p: ValueParser<'T>) (a: Arg) : ArgKey<'T> = { Arg = parserWith p a; Parse = p.Run }

    let private same (ignoreCase: bool) (a: string) (b: string) =
        System.String.Equals(
            a,
            b,
            if ignoreCase then System.StringComparison.OrdinalIgnoreCase else System.StringComparison.Ordinal
        )

    /// The possible value that `v` names or is an alias of (case-insensitive with `ignoreCase`).
    let internal tryFindValue (a: Arg) (v: string) : PossibleValue option =
        a.PossibleValues
        |> List.tryFind (fun pv -> same a.IgnoreCase pv.Name v || pv.Aliases |> List.exists (same a.IgnoreCase v))

    /// The possible values not hidden from help, completions and suggestions.
    let internal visibleValues (a: Arg) : PossibleValue list =
        a.PossibleValues |> List.filter (fun pv -> not pv.Hidden)

    /// Whether `name` starts with `prefix`, honouring `ignoreCase`.
    let internal startsWithValue (a: Arg) (prefix: string) (name: string) : bool =
        name.StartsWith(
            prefix,
            if a.IgnoreCase then System.StringComparison.OrdinalIgnoreCase else System.StringComparison.Ordinal
        )

    /// Check one value against the arg's possible values, then its parser, then its validator, and return
    /// the value to store: the canonical name when it matched a possible value or alias, else `v`. The
    /// parser and validator see the canonical value.
    let resolveValueWith (m: Messages) (a: Arg) (v: string) : Result<string, string> =
        let canonical =
            if a.PossibleValues.IsEmpty then
                Ok v
            else
                match tryFindValue a v with
                | Some pv -> Ok pv.Name
                | None ->
                    match visibleValues a with
                    | [] -> Error m.WhyNotAccepted
                    | vs -> Error(m.WhyExpectedOneOf(vs |> List.map (fun pv -> pv.Name)))
        canonical
        |> Result.bind (fun c ->
            let parsed =
                match a.ValueParser with
                | Some p -> p c
                | None -> Ok()
            match parsed, a.Validator with
            | Error e, _ -> Error e
            | Ok(), Some f -> f c
            | Ok(), None -> Ok()
            |> Result.map (fun () -> c))

    /// `resolveValueWith` with the English messages.
    let resolveValue (a: Arg) (v: string) : Result<string, string> = resolveValueWith Messages.english a v

    /// Check one value against the arg's possible values, then its parser, then its validator, wording a
    /// rejected possible value with `m`.
    let checkValueWith (m: Messages) (a: Arg) (v: string) : Result<unit, string> = resolveValueWith m a v |> Result.map ignore

    /// Check one value against the arg's possible values, then its parser, then its validator.
    let checkValue (a: Arg) (v: string) : Result<unit, string> = checkValueWith Messages.english a v

    /// Complete this argument's value at runtime. The function receives the partial word being
    /// completed and returns candidates. The generated shell script calls back into the program for it.
    /// To see the args typed so far, use `completerWith`.
    let completer (f: string -> Candidate list) (a: Arg) = { a with Completer = Some(fun ctx -> f ctx.Word) }

    /// Like `completer`, for suggestions without descriptions.
    let completerValues (f: string -> string list) (a: Arg) =
        { a with Completer = Some(fun ctx -> f ctx.Word |> List.map (fun v -> { Value = v; Help = None })) }

    /// Complete this argument's value at runtime from a `CompletionContext`: the partially parsed `Matches` of
    /// the words before the cursor, the word being completed, the arg and the subcommand path. The result is
    /// returned as is, not filtered by the word.
    let completerWith (f: CompletionContext -> Candidate list) (a: Arg) = { a with Completer = Some f }

    /// Like `completerWith`, for suggestions without descriptions.
    let completerValuesWith (f: CompletionContext -> string list) (a: Arg) =
        { a with Completer = Some(fun ctx -> f ctx |> List.map (fun v -> { Value = v; Help = None })) }

    let requires (id: string) (a: Arg) = { a with Requires = a.Requires @ [ id ] }
    let conflictsWith (id: string) (a: Arg) = { a with ConflictsWith = a.ConflictsWith @ [ id ] }
    let requiredUnless (id: string) (a: Arg) = { a with RequiredUnless = a.RequiredUnless @ [ id ] }

    /// Required when arg `id` has `value` (given on the command line or by its environment variable; a default
    /// does not count). Repeated calls are alternatives: any one of them makes this arg required. The value is
    /// matched like the other arg's possible values, so an alias or a different case (`ignoreCase`) works.
    let requiredIfEq (id: string) (value: string) (a: Arg) =
        { a with RequiredIfEq = a.RequiredIfEq @ [ [ id, value ] ] }

    /// Required when any of these `(id, value)` pairs matches. Same as one `requiredIfEq` per pair.
    let requiredIfEqAny (pairs: (string * string) list) (a: Arg) =
        { a with RequiredIfEq = a.RequiredIfEq @ (pairs |> List.map (fun p -> [ p ])) }

    /// Required when all of these `(id, value)` pairs match.
    let requiredIfEqAll (pairs: (string * string) list) (a: Arg) =
        if pairs.IsEmpty then a else { a with RequiredIfEq = a.RequiredIfEq @ [ pairs ] }

    /// Required unless all of these args (or groups) are present. `requiredUnless` is the "any" form:
    /// required unless at least one is present.
    let requiredUnlessAll (ids: string list) (a: Arg) = { a with RequiredUnlessAll = a.RequiredUnlessAll @ ids }

    /// When this arg has `value`, arg or group `id` must be present too (`requires` without the condition).
    let requiresIf (value: string) (id: string) (a: Arg) = { a with RequiresIf = a.RequiresIf @ [ value, id ] }

    /// `requiresIf` for several `(value, id)` pairs.
    let requiresIfs (pairs: (string * string) list) (a: Arg) = { a with RequiresIf = a.RequiresIf @ pairs }

    /// When this arg is absent and arg `id` has `value` (command line or environment), take `default`
    /// instead of `defaultValue`. The first matching rule wins. The default is checked like `defaultValue`.
    let defaultValueIf (id: string) (value: string) (default': string) (a: Arg) =
        { a with DefaultIf = a.DefaultIf @ [ id, Some value, default' ] }

    /// Like `defaultValueIf`, with the condition "arg `id` is present".
    let defaultValueIfPresent (id: string) (default': string) (a: Arg) =
        { a with DefaultIf = a.DefaultIf @ [ id, None, default' ] }

    /// `defaultValueIf` / `defaultValueIfPresent` for several `(id, value option, default)` rules.
    let defaultValueIfs (rules: (string * string option * string) list) (a: Arg) =
        { a with DefaultIf = a.DefaultIf @ rules }

    /// The arg must be used on its own, like `--list-templates`: any other arg or a subcommand on the command
    /// line is an `ExclusiveConflict` error. Only command-line occurrences count, so environment variables and
    /// defaults of other args never conflict (they still appear in `Matches`), and global args are exempt.
    /// When it is used alone, the command's other required args, groups and `subcommandRequired` are not enforced.
    let exclusive (a: Arg) = { a with Exclusive = true }

    let group (g: string) (a: Arg) = { a with Group = a.Group @ [ g ] }

    /// Positional argument at 1-based index.
    let positional (index: int) (a: Arg) = { a with Index = Some index }

    /// Accept between `min` and `max` values (for options this is per occurrence, for positionals total).
    let numArgs (min: int) (max: int) (a: Arg) = { a with MinValues = min; MaxValues = max }

    /// Boolean flag (no value).
    let flag (a: Arg) = { a with Action = SetTrue; MinValues = 0; MaxValues = 0 }

    /// Flag that counts occurrences (`-vvv`).
    let count (a: Arg) = { a with Action = Count; MinValues = 0; MaxValues = 0 }

    /// Option that may be repeated, collecting all values.
    let append (a: Arg) = { a with Action = Append }

    /// Positional/option taking any number of values.
    let manyValues (a: Arg) = { a with Action = Append; MinValues = 1; MaxValues = System.Int32.MaxValue }

    /// Allow the value of an option (the token right after it) or a positional to start with `-`.
    /// For a positional, a dash-leading token is accepted as its value unless it is a known flag
    /// (a trailingVarArg positional accepts known flags too).
    let allowHyphenValues (a: Arg) = { a with AllowHyphenValues = true }

    /// Last positional: after its first value, every remaining token is taken verbatim (no flag,
    /// subcommand, help or version handling). Implies multi-value: if the arg is not already
    /// multi-value (MaxValues > 1) it becomes Append with 1..Int32.MaxValue values.
    let trailingVarArg (a: Arg) =
        if a.MaxValues > 1 then
            { a with TrailingVarArg = true }
        else
            { a with TrailingVarArg = true; Action = Append; MinValues = 1; MaxValues = System.Int32.MaxValue }

    /// Let a boolean flag with a long name also be turned off with `--no-<long>` (and `--no-<alias>`).
    /// `--color --no-color` and `--no-color --color` are not errors: the last one given wins, and either
    /// beats the arg's environment variable. A negated flag counts as not given for `requires`,
    /// `conflictsWith` and groups (but still satisfies `required`). Help shows `--[no-]color`.
    let negatable (a: Arg) = { a with Negatable = true }

    /// When this arg is given, remove `id` (an arg or group id) as if it was not: the later one wins
    /// instead of causing a conflict or both being set. Give an arg its own id to keep only the last
    /// occurrence of an `append` option. An overridden arg's environment variable is ignored too.
    let overridesWith (id: string) (a: Arg) = { a with OverridesWith = a.OverridesWith @ [ id ] }

    /// The value an option takes when given without one: `--color` = `always`, `--color=never` = `never`,
    /// absent = `defaultValue`. Allows zero values (`numArgs 0 1`). Without `requireEquals`, a
    /// following word that is not a flag is taken as the value, so `--color file` reads `file` as the value.
    let defaultMissingValue (v: string) (a: Arg) = { a with DefaultMissing = Some v; MinValues = 0 }

    /// The option takes its value only as `--opt=value` or `-o=value`. `--opt value` is a usage error with a
    /// tip, and `--opt` alone uses `defaultMissingValue` if there is one. Avoids the ambiguity of an optional value.
    let requireEquals (a: Arg) = { a with RequireEquals = true }

    let isPositional (a: Arg) = a.Index.IsSome
    let takesValue (a: Arg) =
        match a.Action with
        | Set
        | Append -> true
        | _ -> false
