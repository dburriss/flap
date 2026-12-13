namespace Flap

open Flexi.Json

/// What a plugin said about itself in its `--flap-describe` output (`App.plugin`).
type PluginInfo =
    { /// The host the plugin was written for.
      Host: string
      /// The plugin's name (`foo` for `app-foo`).
      Name: string
      /// Its version, when it has one.
      Version: string option
      /// The oldest host contract version it works with (`PluginOptions.minHostApi`), when it says so.
      MinHostApi: int option
      /// Whether it reads the contract from `--flap-contract` words (`"contractFlag": true`), so the host gives it
      /// the contract there instead of in `FLAP_PLUGIN_*` variables. Only an `App.plugin` program says so.
      ContractFlag: bool
      /// Its command tree, as `Plugin.ofSpec` rebuilds it from the spec.
      Command: Command }

/// Reads what a plugin printed for `--flap-describe` (or any `Docs.spec` JSON) back into a `Command`. Pure.
module Plugin =

    exception private SpecError of string

    let private fail (path: string) (message: string) : 'a = raise (SpecError(path + ": " + message))

    let private find (name: string) (props: (string * JsonValue) array) : JsonValue option =
        props |> Array.tryFind (fun (k, _) -> k = name) |> Option.map snd |> Option.filter (fun v -> v <> JsonValue.Null)

    let private at (path: string) (name: string) = if path = "" then name else path + "." + name

    let private record (path: string) (v: JsonValue) : (string * JsonValue) array =
        match v with
        | JsonValue.Record props -> props
        | _ -> fail path "expected an object"

    let private str (path: string) (name: string) (props: (string * JsonValue) array) : string =
        match find name props with
        | Some(JsonValue.String s) -> s
        | Some _ -> fail (at path name) "expected a string"
        | None -> fail (at path name) "missing"

    let private strOpt (path: string) (name: string) (props: (string * JsonValue) array) : string option =
        match find name props with
        | Some(JsonValue.String s) -> Some s
        | Some _ -> fail (at path name) "expected a string"
        | None -> None

    let private bool' (path: string) (name: string) (props: (string * JsonValue) array) : bool =
        match find name props with
        | Some(JsonValue.Boolean b) -> b
        | Some _ -> fail (at path name) "expected true or false"
        | None -> false

    let private intOpt (path: string) (name: string) (props: (string * JsonValue) array) : int option =
        match find name props with
        | Some(JsonValue.Integer n) -> Some(int n)
        | Some _ -> fail (at path name) "expected a whole number"
        | None -> None

    let private items (path: string) (name: string) (props: (string * JsonValue) array) : JsonValue list =
        match find name props with
        | Some(JsonValue.Array xs) -> List.ofArray xs
        | Some _ -> fail (at path name) "expected a list"
        | None -> []

    let private strs (path: string) (name: string) (props: (string * JsonValue) array) : string list =
        items path name props
        |> List.mapi (fun i v ->
            match v with
            | JsonValue.String s -> s
            | _ -> fail (at path name + "[" + string i + "]") "expected a string")

    let private char' (path: string) (name: string) (s: string) : char =
        if s.Length = 1 then s.[0] else fail (at path name) "expected a single character"

    let private action (path: string) (s: string) : ArgAction =
        match s with
        | "set" -> Set
        | "append" -> Append
        | "setTrue" -> SetTrue
        | "setFalse" -> SetFalse
        | "count" -> Count
        | "help" -> Help
        | "version" -> Version
        | other -> fail path ("unknown action '" + other + "'")

    let private hint (path: string) (extensions: string list) (s: string) : ValueHint =
        match s with
        | "anyPath" -> AnyPath
        | "filePath" -> FilePath
        | "dirPath" -> DirPath
        | "fileWithExt" -> FileWithExt extensions
        | "other" -> Other
        | other -> fail path ("unknown value hint '" + other + "'")

    let private possibleValue (path: string) (v: JsonValue) : PossibleValue =
        let p = record path v
        let pv = PossibleValue.create (str path "name" p)
        let pv = match strOpt path "help" p with Some h -> PossibleValue.help h pv | None -> pv
        let pv = strs path "aliases" p |> List.fold (fun pv a -> PossibleValue.alias a pv) pv
        if bool' path "hidden" p then PossibleValue.hidden pv else pv

    let private arg (path: string) (v: JsonValue) : Arg =
        let p = record path v
        let id = str path "id" p
        let a = Arg.create id
        let shortAliases = strs path "shortAliases" p |> List.map (char' path "shortAliases")
        { a with
            Short = strOpt path "short" p |> Option.map (char' path "short")
            Long = strOpt path "long" p
            Aliases = strs path "aliases" p
            ShortAliases = shortAliases
            VisibleShortAliases = shortAliases
            HelpText = strOpt path "help" p
            LongHelp = strOpt path "longHelp" p
            ValueName = strOpt path "valueName" p
            Action = action (at path "action") (defaultArg (strOpt path "action" p) "set")
            Required = bool' path "required" p
            Default = strOpt path "default" p
            Env = strOpt path "env" p
            Index = (if str path "kind" p = "positional" then Some(defaultArg (intOpt path "index" p) 1) else None)
            MinValues = defaultArg (intOpt path "minValues" p) a.MinValues
            MaxValues =
                (match find "maxValues" p with
                 | Some _ -> defaultArg (intOpt path "maxValues" p) a.MaxValues
                 | None when p |> Array.exists (fun (k, _) -> k = "maxValues") -> CompletionModel.unbounded
                 | None -> a.MaxValues)
            Delimiter = strOpt path "delimiter" p |> Option.map (char' path "delimiter")
            PossibleValues = items path "possibleValues" p |> List.mapi (fun i x -> possibleValue (path + ".possibleValues[" + string i + "]") x)
            IgnoreCase = bool' path "ignoreCase" p
            Hidden = bool' path "hidden" p
            Global = bool' path "global" p
            Requires = strs path "requires" p
            ConflictsWith = strs path "conflictsWith" p
            RequiredUnless = strs path "requiredUnless" p
            Exclusive = bool' path "exclusive" p
            Group = strs path "groups" p
            Negatable = bool' path "negatable" p
            DefaultMissing = strOpt path "defaultMissing" p
            RequireEquals = bool' path "requireEquals" p
            HelpHeading = strOpt path "helpHeading" p
            ValueHint = strOpt path "valueHint" p |> Option.map (hint (at path "valueHint") (strs path "extensions" p)) }

    let rec private command (path: string) (v: JsonValue) : Command =
        let p = record path v
        let name = str path "name" p
        let path = if path = "" then name else path
        let argNodes = items path "args" p |> List.mapi (fun i x -> i, x)
        let isBuiltin (x: JsonValue) = match x with JsonValue.Record props -> bool' path "builtin" props | _ -> false
        let builtins = argNodes |> List.filter (fun (_, x) -> isBuiltin x) |> List.map (fun (i, x) -> str (path + ".args[" + string i + "]") "id" (record path x))
        let args =
            argNodes
            |> List.filter (fun (_, x) -> not (isBuiltin x))
            |> List.map (fun (i, x) -> arg (path + ".args[" + string i + "]") x)
        let groups =
            items path "groups" p
            |> List.mapi (fun i x ->
                let gp = path + ".groups[" + string i + "]"
                let g = record gp x
                { GroupId = str gp "id" g
                  Members = strs gp "members" g
                  GroupRequired = bool' gp "required" g
                  Multiple = bool' gp "multiple" g })
        let examples =
            items path "examples" p
            |> List.mapi (fun i x ->
                let ep = path + ".examples[" + string i + "]"
                let e = record ep x
                str ep "command" e, defaultArg (strOpt ep "description" e) "")
        let subs = items path "commands" p |> List.mapi (fun i x -> command (path + ".commands[" + string i + "]") x)
        let c = Command.create name
        { c with
            CommandAliases = strs path "aliases" p
            About = strOpt path "about" p
            LongAbout = strOpt path "longAbout" p
            VersionText = strOpt path "version" p
            Author = strOpt path "author" p
            HiddenCommand = bool' path "hidden" p
            SubcommandRequired = bool' path "subcommandRequired" p
            Args = args
            Groups = groups
            Examples = examples
            Subcommands = subs
            HelpFlag = List.contains "help" builtins
            VersionFlag = List.contains "version" builtins }

    // The command of a bare spec: the root carries `specVersion`, which must be the one this Flap reads.
    let private specRoot (path: string) (v: JsonValue) : Command =
        let p = record path v
        match intOpt path "specVersion" p with
        | Some n when n = Docs.specVersion -> command path v
        | Some n -> fail (at path "specVersion") ("unsupported version " + string n + " (this Flap reads " + string Docs.specVersion + ")")
        | None -> fail (at path "specVersion") "missing"

    /// Read a plugin's describe output into what it says about itself: the envelope `App.plugin` prints
    /// (`flapPlugin`, `host`, `name`, `version`, `command`). A `flapPlugin` or `specVersion` this Flap does not
    /// know is an `Error`, and so is malformed JSON or a field of the wrong type; the message names the field.
    let ofEnvelope (json: string) : Result<PluginInfo, string> =
        match JsonValue.TryParseResult json with
        | Error e -> Error("not valid JSON: " + e.Message)
        | Ok root ->
            try
                let p = record "" root
                match intOpt "" "flapPlugin" p with
                | None -> fail "flapPlugin" "missing (is this a plugin's describe output?)"
                | Some n when n <> PluginHost.version ->
                    fail "flapPlugin" ("unsupported version " + string n + " (this Flap reads " + string PluginHost.version + ")")
                | Some _ -> ()
                let cmd =
                    match find "command" p with
                    | Some c -> specRoot "command" c
                    | None -> fail "command" "missing"
                Ok
                    { Host = str "" "host" p
                      Name = str "" "name" p
                      Version = strOpt "" "version" p
                      MinHostApi = intOpt "" "minHostApi" p
                      ContractFlag = bool' "" "contractFlag" p
                      Command = cmd }
            with SpecError message ->
                Error message

    /// The inverse of `Docs.spec`: the `Command` a spec describes, or the command inside a plugin's envelope
    /// (`ofEnvelope` gives the rest of it). So `Docs.spec o cmd |> Plugin.ofSpec |> Result.map (Docs.spec o)` gives the
    /// same text back. Only what the spec carries is rebuilt: names, aliases, help texts, args with their kinds,
    /// values, defaults, relationships and hints, groups, examples and subcommands; handlers, validators,
    /// completers and theme are not in it. Help and version flags are on or off as the spec lists them. A spec
    /// written without hidden items (the default) has none. Unknown fields are ignored; an unknown `specVersion`
    /// or `flapPlugin` is an `Error`.
    let ofSpec (json: string) : Result<Command, string> =
        match JsonValue.TryParseResult json with
        | Error e -> Error("not valid JSON: " + e.Message)
        | Ok root ->
            match root with
            | JsonValue.Record props when props |> Array.exists (fun (k, _) -> k = "flapPlugin") ->
                ofEnvelope json |> Result.map (fun info -> info.Command)
            | _ ->
                try
                    Ok(specRoot "" root)
                with SpecError message ->
                    Error message
