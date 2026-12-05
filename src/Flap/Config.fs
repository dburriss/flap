namespace Flap

/// One config value (or list of values) and where it came from, for error messages.
type ConfigEntry =
    { /// The raw values: one for a scalar, several for a list.
      Values: string list
      /// Where it was loaded from, such as a file path (`/home/d/.config/myapp/config.yaml`).
      Origin: string }

/// Config values as plain data: flat keys joined with `.` (`server.port`, `remote.add.url`). Keys ignore case and
/// treat `_` and `-` alike (they are stored normalised). Build one with `Config.ofList`, merge several with
/// `Config.layer`, or load files with `ConfigFiles`. The parser reads it like it reads the environment: it is
/// passed in, never fetched.
type Config =
    { Entries: Map<string, ConfigEntry> }

[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Config =

    /// A key in its stored form: lower case, `_` written as `-`.
    let normalize (key: string) : string = key.Trim().ToLowerInvariant().Replace('_', '-')

    /// The key for a path of names: `Config.key [ "server"; "port" ]` is `server.port`.
    let key (parts: string list) : string = parts |> List.map normalize |> String.concat "."

    /// No values.
    let empty : Config = { Entries = Map.empty }

    let isEmpty (c: Config) : bool = c.Entries.IsEmpty

    /// Add one entry (replacing an earlier one with the same key).
    let add (key: string) (values: string list) (origin: string) (c: Config) : Config =
        { Entries = Map.add (normalize key) { Values = values; Origin = origin } c.Entries }

    /// Config from `(key, values)` pairs, all with the same origin. A scalar is a one-element list.
    let ofList (origin: string) (entries: (string * string list) list) : Config =
        entries |> List.fold (fun c (k, v) -> add k v origin c) empty

    /// Merge layers in order: a later layer wins per key. A list replaces the earlier list, it is not appended.
    /// Put the least specific source (system) first and the most specific (an explicit `--config` file) last.
    let layer (layers: Config list) : Config =
        { Entries = layers |> List.fold (fun acc c -> Map.fold (fun m k v -> Map.add k v m) acc c.Entries) Map.empty }

    let tryFind (key: string) (c: Config) : ConfigEntry option = Map.tryFind (normalize key) c.Entries

    /// The keys, sorted.
    let keys (c: Config) : string list = c.Entries |> Map.toList |> List.map fst

    // The key of an arg inside its command's section; None when the arg is not read from config.
    let private baseKey (a: Arg) : string option =
        if a.NoConfig || a.Action = Help || a.Action = Version then None
        else
            match a.ConfigKey, a.Index with
            | Some k, _ -> Some k
            | None, Some _ -> None // a positional is read from config only with an explicit key
            | None, None -> Some(defaultArg a.Long a.Id)

    /// The keys to look for the arg in, most specific first. `section` is the subcommand names from the root to
    /// the command being parsed (`["remote"; "add"]`). An own arg has one key; a global arg inherited from
    /// above is also looked up in the enclosing sections, down to the root.
    let candidateKeys (section: string list) (inherited: bool) (a: Arg) : string list =
        match baseKey a with
        | None -> []
        | Some k ->
            let upTo n = key (List.truncate n section @ [ k ])
            if inherited then [ section.Length .. -1 .. 0 ] |> List.map upTo |> List.distinct
            else [ upTo section.Length ]

    /// Every key some arg of the command tree can be read from. A global arg counts in every section.
    let knownKeys (root: Command) : Set<string> =
        let rec sections (path: string list) (c: Command) : string list list =
            path :: (c.Subcommands |> List.collect (fun s -> sections (path @ [ s.Name ]) s))
        let all = sections [] root
        let rec go (path: string list) (c: Command) : string list =
            (c.Args
             |> List.collect (fun a ->
                 if a.Global then
                     all |> List.collect (fun sec -> candidateKeys sec false a)
                 else
                     candidateKeys path false a))
            @ (c.Subcommands |> List.collect (fun s -> go (path @ [ s.Name ]) s))
        go [] root |> Set.ofList

    /// The config keys that match no arg of `cmd`, with the origin of each, sorted by key.
    let unknownKeys (cmd: Command) (c: Config) : (string * string) list =
        let known = knownKeys cmd
        c.Entries
        |> Map.toList
        |> List.filter (fun (k, _) -> not (known.Contains k))
        |> List.map (fun (k, e) -> k, e.Origin)

/// The automatic environment variable names of `Command.envPrefix`.
module EnvPrefix =

    let private part (s: string) : string = s.ToUpperInvariant().Replace('-', '_').Replace('.', '_').Replace(' ', '_')

    // Options and flags get a variable; positionals, `-h` / `-V` and opted-out args do not.
    let private eligible (a: Arg) : bool =
        a.Env.IsNone && not a.NoEnv && a.Index.IsNone && a.Action <> Help && a.Action <> Version

    /// The variable of arg `a` of the command at `path` (`["remote"; "add"]`): `MYAPP_REMOTE_ADD_URL`.
    let name (prefix: string) (path: string list) (a: Arg) : string =
        (part (prefix.TrimEnd '_') :: (path @ [ defaultArg a.Long a.Id ] |> List.map part)) |> String.concat "_"

    /// The command tree with `Arg.Env` filled in from the root's prefix; the result has no prefix left, so
    /// resolving it again changes nothing. A command without a prefix is returned as it is.
    let resolve (root: Command) : Command =
        match root.EnvPrefix with
        | None -> root
        | Some prefix ->
            let rec go (path: string list) (c: Command) : Command =
                { c with
                    EnvPrefix = None
                    Args =
                        c.Args
                        |> List.map (fun a -> if eligible a then { a with Env = Some(name prefix path a) } else a)
                    Subcommands = c.Subcommands |> List.map (fun s -> go (path @ [ s.Name ]) s) }
            go [] root

    /// Every `(arg id, variable)` of a resolved tree, for checks.
    let all (resolved: Command) : (string * string) list =
        let rec go (c: Command) : (string * string) list =
            (c.Args |> List.choose (fun a -> a.Env |> Option.map (fun e -> a.Id, e)))
            @ (c.Subcommands |> List.collect go)
        go resolved
