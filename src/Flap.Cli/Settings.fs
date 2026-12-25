namespace Flap.Cli

open Flap
open Foncig

/// What a config file can set: defaults for the global options and the prompts, and a style per log level. Every
/// field is `None` (or empty) when no file sets it; the command line and the environment win over all of them
/// (see `Env`).
type Settings =
    { /// `theme: NAME`, already checked against `Theme.names`.
      Theme: string option
      /// `width: N`.
      Width: int option
      /// `ascii: true`.
      Ascii: bool option
      /// `color: false` turns colour off, as `--no-color` does.
      Color: bool option
      /// `clear: true` erases each prompt once answered, as `--clear` does.
      Clear: bool option
      /// `non-interactive: true` never waits for input, as `--non-interactive` does.
      NonInteractive: bool option
      /// `log: { warn: "bold yellow" }`: the style of a `flap log` level, by level name (lower case).
      LogStyles: Map<string, string> }

/// A config file `flap` looked for: its path, and whether it was there (and read).
type ConfigFile = { Path: string; Found: bool }

/// The config files read: the settings, the merged config (for where each value came from) and every file looked
/// for, in the order they are layered.
type Loaded =
    { Settings: Settings
      Config: Config
      Files: ConfigFile list }

/// Finds and reads `flap`'s config files with Foncig. Pure: the files come from a `read` function and the
/// environment from a lookup, so tests give both. Later layers win:
///
/// 1. `<config dir>/flap/config.yaml` (also `.yml`, `.json`): `~/.config/flap` or `$XDG_CONFIG_HOME/flap`,
///    `%APPDATA%\flap` on Windows (see `Dirs.configDirWith`);
/// 2. `.flap.yaml` (also `.yml`, `.json`) in the current directory;
/// 3. the file named by `FLAP_CONFIG`, which must exist.
///
/// In each of the first two layers the first file that exists is read. Keys are case-insensitive; unknown keys
/// are ignored, so files can be shared with newer versions of `flap`.
module Settings =

    /// The environment variable naming a config file to read last.
    let variable = "FLAP_CONFIG"

    /// No setting from any file.
    let empty : Settings =
        { Theme = None
          Width = None
          Ascii = None
          Color = None
          Clear = None
          NonInteractive = None
          LogStyles = Map.empty }

    /// The log levels a file can style (`log.<level>`).
    let logLevels = [ "debug"; "info"; "warn"; "error"; "fatal" ]

    let private extensions = [ "yaml"; "yml"; "json" ]

    /// The files of the two searched layers, least specific first; in each the first that exists is read.
    let layers (env: string -> string option) (os: Os) : string list list =
        let sep = if os = Os.Windows then "\\" else "/"
        let user =
            match Dirs.configDirWith env os "flap" with
            | Some dir -> [ for ext in extensions -> dir + sep + "config." + ext ]
            | None -> []
        let project = [ for ext in extensions -> ".flap." + ext ]
        [ user; project ] |> List.filter (fun l -> not l.IsEmpty)

    let private source (path: string) (text: string) : ConfigSource =
        if path.EndsWith(".json", System.StringComparison.OrdinalIgnoreCase) then
            JsonSource.fromText path text
        else
            YamlSource.fromText path text

    // Each key is decoded on its own and the errors collected here, not with a chain of `and!`: that nests a tuple
    // per key, and Native AOT gives up on the generic expansion (IL3054) and would throw at run time.
    let private decode (cfg: Config) : Result<Settings, ConfigError list> =
        let errors = ResizeArray<ConfigError>()
        let field (reader: Reader<'a>) (key: string) : 'a option =
            match Decode.run (Decode.optionalWith reader key) cfg with
            | Ok v -> v
            | Error es ->
                errors.AddRange es
                None
        let s =
            { empty with
                Theme = field Readers.string "Theme"
                Width = field Readers.int "Width"
                Ascii = field Readers.bool "Ascii"
                Color = field Readers.bool "Color"
                Clear = field Readers.bool "Clear"
                NonInteractive = field Readers.bool "Non-Interactive" }
        if errors.Count = 0 then Ok s else Error(List.ofSeq errors)

    // Where a key was set, for an error about its value.
    let private origin (cfg: Config) (key: string) : string =
        match Config.tryOrigin cfg key with
        | Some p -> " [set by " + Provenance.describe p + "]"
        | None -> ""

    // The checks the decoder cannot make: a theme Flap knows, a width above zero.
    let private check (cfg: Config) (s: Settings) : string list =
        [ match s.Theme with
          | Some t when (Flap.Console.Theme.tryFind t).IsNone ->
              "Key 'theme' is '" + t + "', not one of " + String.concat ", " Flap.Console.Theme.names + origin cfg "Theme"
          | _ -> ()
          match s.Width with
          | Some w when w < 1 -> "Key 'width' must be at least 1, not " + string w + origin cfg "Width"
          | _ -> () ]

    let private logStyles (cfg: Config) : Map<string, string> =
        logLevels
        |> List.choose (fun level -> Config.tryGet cfg ("Log:" + level) |> Option.map (fun v -> level, v))
        |> Map.ofList

    /// Read the config files: `read` gives a file's text, or `None` when there is no such file. The errors are
    /// whole sentences (with the file, line and column when there are any), all of them at once.
    let load (read: string -> string option) (env: string -> string option) (os: Os) : Result<Loaded, string list> =
        let searched =
            layers env os
            |> List.map (fun candidates ->
                let found = candidates |> List.tryPick (fun p -> read p |> Option.map (fun text -> p, text))
                let files =
                    candidates
                    |> List.map (fun p -> { Path = p; Found = (match found with Some(f, _) -> f = p | None -> false) })
                files, found)

        let explicit' =
            env variable
            |> Option.filter (fun p -> p.Trim() <> "")
            |> Option.map (fun p -> p, read p)

        let files =
            (searched |> List.collect fst)
            @ (match explicit' with
               | Some(p, text) -> [ { Path = p; Found = text.IsSome } ]
               | None -> [])

        let missing =
            match explicit' with
            | Some(p, None) -> [ variable + " names " + p + ", which does not exist" ]
            | _ -> []

        let sources =
            (searched |> List.choose snd)
            @ (match explicit' with
               | Some(p, Some text) -> [ p, text ]
               | _ -> [])

        if not missing.IsEmpty then
            Error missing
        else
            let builder = sources |> List.fold (fun b (p, text) -> ConfigBuilder.add (source p text) b) ConfigBuilder.empty
            match ConfigBuilder.build builder with
            | Error errors -> Error(errors |> List.map ConfigError.describe)
            | Ok cfg ->
                match decode cfg with
                | Error errors -> Error(errors |> List.map ConfigError.describe)
                | Ok s ->
                    match check cfg s with
                    | [] ->
                        Ok
                            { Settings = { s with LogStyles = logStyles cfg }
                              Config = cfg
                              Files = files }
                    | problems -> Error problems

    /// Where the value of `key` came from (the file, line and column), when a file set it.
    let originOf (loaded: Loaded) (key: string) : string option =
        Config.tryOrigin loaded.Config key |> Option.map Provenance.describe
