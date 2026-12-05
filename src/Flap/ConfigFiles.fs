namespace Flap

open Flexi.Json
open Flexi.Yaml

/// Why a config file could not be turned into a `Config`.
type ConfigError =
    { /// The file (or other origin) that failed.
      Origin: string
      Message: string
      Line: int option
      Column: int option }

module ConfigError =
    /// `cannot read config file ./.myapp.yaml (line 4, column 3): mapping values are not allowed here`.
    let render (e: ConfigError) : string =
        let pos =
            match e.Line, e.Column with
            | Some l, Some c -> " (line " + string l + ", column " + string c + ")"
            | Some l, None -> " (line " + string l + ")"
            | _ -> ""
        "cannot read config file " + e.Origin + pos + ": " + e.Message

/// Reads JSON and YAML into a `Config` (flat dotted keys), with `Flexi.Json` and `Flexi.Yaml`. The `parse...`
/// functions are pure (text in); `loadFile` and the search functions touch the file system (.NET only).
///
/// Mappings become sections (`server: { port: 80 }` is `server.port`); a list of plain values is a list; `null` is
/// skipped; numbers, booleans and timestamps keep the text they were written as. A list that holds mappings or
/// lists is an error, because a flat key cannot name its items. JSON is strict (no comments); a YAML file may
/// be empty. TOML is not supported yet.
module ConfigFiles =

    // A document reduced to what a config needs.
    type private Node =
        | NNull
        | NScalar of string
        | NList of Node list
        | NMap of (string * Node) list

    let private pointer (path: string list) : string =
        path |> List.map (fun s -> "/" + s.Replace("~", "~0").Replace("/", "~1")) |> String.concat ""

    let private lookup (text: System.Collections.Generic.IDictionary<string, string>) (path: string list) (fallback: string) =
        match text.TryGetValue(pointer path) with
        | true, t -> t
        | _ -> fallback

    let rec private ofJson (numbers: System.Collections.Generic.IDictionary<string, string>) (path: string list) (v: JsonValue) : Node =
        match v with
        | JsonValue.Null -> NNull
        | JsonValue.Boolean b -> NScalar(if b then "true" else "false")
        | JsonValue.Integer n -> NScalar(lookup numbers path (string n))
        | JsonValue.Float f -> NScalar(lookup numbers path (string f))
        | JsonValue.String s -> NScalar s
        | JsonValue.Array items -> items |> Array.mapi (fun i x -> ofJson numbers (path @ [ string i ]) x) |> List.ofArray |> NList
        | JsonValue.Record props -> props |> Array.map (fun (k, x) -> k, ofJson numbers (path @ [ k ]) x) |> List.ofArray |> NMap

    // The text of a timestamp when the document's own text is not at hand. Built from the parts: formatting a
    // `DateTimeOffset` is not available under Fable.
    let private timestampText (t: System.DateTimeOffset) : string =
        let two (n: int) = (if n < 10 then "0" else "") + string n
        string t.Year + "-" + two t.Month + "-" + two t.Day + "T" + two t.Hour + ":" + two t.Minute + ":" + two t.Second

    // A YAML key is any scalar; config keys are text.
    let private yamlKey (k: YamlValue) : string =
        match k with
        | YamlValue.String s -> s
        | YamlValue.Boolean b -> if b then "true" else "false"
        | YamlValue.Number n -> string n
        | YamlValue.Float f -> string f
        | other -> string other

    let rec private ofYaml
        (numbers: System.Collections.Generic.IDictionary<string, string>)
        (times: System.Collections.Generic.IDictionary<string, string>)
        (path: string list)
        (v: YamlValue)
        : Node =
        match v with
        | YamlValue.Null -> NNull
        | YamlValue.Boolean b -> NScalar(if b then "true" else "false")
        | YamlValue.Number n -> NScalar(lookup numbers path (string n))
        | YamlValue.Float f -> NScalar(lookup numbers path (string f))
        | YamlValue.String s -> NScalar s
        | YamlValue.Timestamp t -> NScalar(lookup times path (timestampText t))
        | YamlValue.Sequence items -> items |> Array.mapi (fun i x -> ofYaml numbers times (path @ [ string i ]) x) |> List.ofArray |> NList
        | YamlValue.Mapping props -> props |> Array.map (fun (k, x) -> let k = yamlKey k in k, ofYaml numbers times (path @ [ k ]) x) |> List.ofArray |> NMap

    // Flatten a document into entries, or say which key cannot be represented.
    let private flatten (origin: string) (root: Node) : Result<Config, ConfigError> =
        let fail (message: string) =
            Error { Origin = origin; Message = message; Line = None; Column = None }
        let rec go (prefix: string list) (acc: Config) (node: Node) : Result<Config, ConfigError> =
            let key () = String.concat "." prefix
            match node with
            | NNull -> Ok acc
            | NScalar s -> Ok(Config.add (key ()) [ s ] origin acc)
            | NList items ->
                let scalars = items |> List.choose (function NScalar s -> Some s | _ -> None)
                if scalars.Length = items.Length then
                    Ok(Config.add (key ()) scalars origin acc)
                elif items |> List.exists (function NMap _ | NList _ -> true | _ -> false) then
                    fail ("key '" + key () + "' is a list of mappings or lists, which a flat config key cannot hold")
                else
                    fail ("key '" + key () + "' is a list with an empty item")
            | NMap props ->
                props
                |> List.fold
                    (fun r (k, v) ->
                        match r with
                        | Error e -> Error e
                        | Ok acc -> go (prefix @ [ k ]) acc v)
                    (Ok acc)
        match root with
        | NNull -> Ok Config.empty
        | NMap _ -> go [] Config.empty root
        | _ -> fail "the top level must be a mapping of keys to values"

    /// Parse JSON text into a `Config`; `origin` names the file in messages and in `ValueSource.Config`.
    let parseJson (origin: string) (text: string) : Result<Config, ConfigError> =
        match JsonValue.TryParseWithMetadata text with
        | Error e -> Error { Origin = origin; Message = e.Message; Line = Some e.Pos.Line; Column = Some e.Pos.Column }
        | Ok parsed -> flatten origin (ofJson parsed.NumberText [] parsed.Root)

    /// Parse YAML text into a `Config` (an empty document is an empty config).
    let parseYaml (origin: string) (text: string) : Result<Config, ConfigError> =
        try
            let parsed = YamlValue.ParseWithMetadata text
            flatten origin (ofYaml parsed.NumberText parsed.TimestampText [] parsed.Root)
        with
        | :? YamlParseException as e ->
            // The message ends with " at line L, column C" and a snippet; the position is kept in its own fields.
            let first = (match e.Message.IndexOf '\n' with | -1 -> e.Message | i -> e.Message.Substring(0, i))
            let suffix = " at line " + string e.Line + ", column " + string e.Column
            let message = if first.EndsWith suffix then first.Substring(0, first.Length - suffix.Length) else first
            Error { Origin = origin; Message = message; Line = Some e.Line; Column = Some e.Column }
        | e -> Error { Origin = origin; Message = e.Message; Line = None; Column = None }

    let private extension (path: string) : string =
        let name = path.Substring((max (path.LastIndexOf '/') (path.LastIndexOf '\\')) + 1)
        match name.LastIndexOf '.' with
        | -1 -> ""
        | i -> name.Substring(i).ToLowerInvariant()

    /// Parse text by the extension of `origin`: `.json`, `.yaml` or `.yml`.
    let parse (origin: string) (text: string) : Result<Config, ConfigError> =
        match extension origin with
        | ".json" -> parseJson origin text
        | ".yaml"
        | ".yml" -> parseYaml origin text
        | ext ->
            Error
                { Origin = origin
                  Message =
                    "unsupported config file type '" + (if ext = "" then "(none)" else ext) + "'; use .json, .yaml or .yml"
                  Line = None
                  Column = None }

#if !FABLE_COMPILER
    /// Read and parse a file by its extension. A missing or unreadable file is an `Error`. .NET only.
    let loadFile (path: string) : Result<Config, ConfigError> =
        let text =
            try
                Ok(System.IO.File.ReadAllText path)
            with
            | :? System.IO.FileNotFoundException
            | :? System.IO.DirectoryNotFoundException ->
                Error { Origin = path; Message = "file not found"; Line = None; Column = None }
            | e -> Error { Origin = path; Message = e.Message; Line = None; Column = None }
        text |> Result.bind (parse path)
#endif

/// Where config files are looked for: layers from the least to the most specific, each a list of candidate files
/// of which the first that exists is used, plus the arg that names an explicit file (loaded last, so it wins;
/// it must exist). Used by `Command.parseWithConfigFiles`.
type ConfigSearch =
    { /// Each layer: candidate paths, the first existing one is read. The first layer is the least specific.
      Layers: string list list
      /// The id of the arg that names an explicit config file (`Arg.configFile` has the id `config`); `None` for
      /// no explicit file.
      ExplicitArg: string option }

module ConfigSearch =
    /// No layers, and `--config` (arg id `config`) as the explicit file.
    let empty : ConfigSearch = { Layers = []; ExplicitArg = Some "config" }

    /// Add a layer (more specific than those before it): the first of `candidates` that exists is read.
    let layer (candidates: string list) (s: ConfigSearch) : ConfigSearch = { s with Layers = s.Layers @ [ candidates ] }

    /// The id of the arg that names an explicit file (default `config`).
    let explicitArg (id: string) (s: ConfigSearch) : ConfigSearch = { s with ExplicitArg = Some id }

    /// No explicit file arg.
    let noExplicit (s: ConfigSearch) : ConfigSearch = { s with ExplicitArg = None }

    /// The usual layers for `app`, from the least to the most specific: the machine directory
    /// (`/etc/app/config.yaml`), the user's config directory (`~/.config/app/config.yaml`), then `.app.yaml` in the
    /// current directory; each also as `.yml` and `.json`. Directories come from `Dirs`.
    let defaultWith (env: string -> string option) (os: Os) (app: string) : ConfigSearch =
        let names (dir: string option) (sep: string) =
            match dir with
            | Some d -> [ for ext in [ "yaml"; "yml"; "json" ] -> d + sep + "config." + ext ]
            | None -> []
        let sep = if os = Os.Windows then "\\" else "/"
        let layers =
            [ names (Dirs.systemConfigDirWith env os app) sep
              names (Dirs.configDirWith env os app) sep
              [ for ext in [ "yaml"; "yml"; "json" ] -> "." + app + "." + ext ] ]
            |> List.filter (fun l -> not l.IsEmpty)
        { empty with Layers = layers }

#if !FABLE_COMPILER
    /// `defaultWith` for this machine. .NET only.
    let defaultFor (app: string) : ConfigSearch =
        defaultWith
            (fun n ->
                match System.Environment.GetEnvironmentVariable n with
                | null -> None
                | v -> Some v)
            (Dirs.currentOs ())
            app

    /// Read the layers of `search` and the explicit file (when one is named) and merge them, least specific
    /// first. Returns the merged `Config` and what could not be read: a missing discovered file is skipped, a
    /// missing explicit file is an error. .NET only.
    let load (explicitPath: string option) (search: ConfigSearch) : Config * ConfigError list =
        let layers =
            search.Layers
            |> List.choose (fun candidates -> candidates |> List.tryFind System.IO.File.Exists)
            |> List.map ConfigFiles.loadFile
        let explicit' = explicitPath |> Option.map ConfigFiles.loadFile |> Option.toList
        let all = layers @ explicit'
        Config.layer (all |> List.choose (function Ok c -> Some c | Error _ -> None)),
        all |> List.choose (function Error e -> Some e | Ok _ -> None)
#endif
