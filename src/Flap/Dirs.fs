namespace Flap

/// The operating system families the standard directories differ for.
[<RequireQualifiedAccess>]
type Os =
    | Linux
    | MacOs
    | Windows

/// Where an app keeps its config, data and cache: the XDG base directories on Linux and macOS
/// (`$XDG_CONFIG_HOME` or `~/.config`, `$XDG_DATA_HOME` or `~/.local/share`, `$XDG_CACHE_HOME` or `~/.cache`) and
/// `%APPDATA%` / `%LOCALAPPDATA%` on Windows. Each directory is `<base>/<app>`; nothing is created.
///
/// The `...With` functions are pure: they take the environment lookup and the operating system, so tests and
/// the parser's callers decide what they see. `Dirs.configDir` and friends read the real ones (.NET only).
module Dirs =

    let private nonEmpty (env: string -> string option) (name: string) : string option =
        env name |> Option.filter (fun v -> v.Trim() <> "")

    let private sep (os: Os) = if os = Os.Windows then "\\" else "/"

    let private join (os: Os) (parts: string list) : string =
        let s = sep os
        match parts with
        | [] -> ""
        | first :: rest -> rest |> List.fold (fun (acc: string) p -> acc.TrimEnd([| '/'; '\\' |]) + s + p) first

    // The XDG rule: a relative value is invalid and ignored.
    let private absolute (os: Os) (v: string) : bool =
        if os = Os.Windows then v.Length > 2 && v.[1] = ':' else v.StartsWith "/"

    /// The user's home directory: `HOME` (`USERPROFILE` on Windows, each falling back to the other).
    let homeWith (env: string -> string option) (os: Os) : string option =
        match os with
        | Os.Windows -> nonEmpty env "USERPROFILE" |> Option.orElse (nonEmpty env "HOME")
        | _ -> nonEmpty env "HOME" |> Option.orElse (nonEmpty env "USERPROFILE")

    let private xdg (env: string -> string option) (os: Os) (variable: string) (fallback: string list) (app: string) =
        match nonEmpty env variable |> Option.filter (absolute os) with
        | Some dir -> Some(join os [ dir; app ])
        | None -> homeWith env os |> Option.map (fun home -> join os ((home :: fallback) @ [ app ]))

    /// The per-user config directory: `~/.config/app` (or `$XDG_CONFIG_HOME/app`); `%APPDATA%\app` on Windows.
    let configDirWith (env: string -> string option) (os: Os) (app: string) : string option =
        match os with
        | Os.Windows ->
            match nonEmpty env "APPDATA" with
            | Some dir -> Some(join os [ dir; app ])
            | None -> homeWith env os |> Option.map (fun h -> join os [ h; "AppData"; "Roaming"; app ])
        | _ -> xdg env os "XDG_CONFIG_HOME" [ ".config" ] app

    /// The per-user data directory: `~/.local/share/app` (or `$XDG_DATA_HOME/app`); `%LOCALAPPDATA%\app` on Windows.
    let dataDirWith (env: string -> string option) (os: Os) (app: string) : string option =
        match os with
        | Os.Windows ->
            match nonEmpty env "LOCALAPPDATA" with
            | Some dir -> Some(join os [ dir; app ])
            | None -> homeWith env os |> Option.map (fun h -> join os [ h; "AppData"; "Local"; app ])
        | _ -> xdg env os "XDG_DATA_HOME" [ ".local"; "share" ] app

    /// The per-user cache directory: `~/.cache/app` (or `$XDG_CACHE_HOME/app`); `%LOCALAPPDATA%\app\cache` on Windows.
    let cacheDirWith (env: string -> string option) (os: Os) (app: string) : string option =
        match os with
        | Os.Windows -> dataDirWith env os app |> Option.map (fun d -> join os [ d; "cache" ])
        | _ -> xdg env os "XDG_CACHE_HOME" [ ".cache" ] app

    /// The machine-wide config directory: `/etc/app`; `%PROGRAMDATA%\app` on Windows (none without `PROGRAMDATA`).
    let systemConfigDirWith (env: string -> string option) (os: Os) (app: string) : string option =
        match os with
        | Os.Windows -> nonEmpty env "PROGRAMDATA" |> Option.map (fun d -> join os [ d; app ])
        | _ -> Some("/etc/" + app)

#if !FABLE_COMPILER
    /// The operating system the program runs on (anything that is not Windows or macOS counts as Linux).
    let currentOs () : Os =
        if System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform System.Runtime.InteropServices.OSPlatform.Windows then
            Os.Windows
        elif System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform System.Runtime.InteropServices.OSPlatform.OSX then
            Os.MacOs
        else
            Os.Linux

    let private realEnv (name: string) : string option =
        match System.Environment.GetEnvironmentVariable name with
        | null -> None
        | v -> Some v

    /// `configDirWith` for this machine. .NET only.
    let configDir (app: string) : string option = configDirWith realEnv (currentOs ()) app
    /// `dataDirWith` for this machine. .NET only.
    let dataDir (app: string) : string option = dataDirWith realEnv (currentOs ()) app
    /// `cacheDirWith` for this machine. .NET only.
    let cacheDir (app: string) : string option = cacheDirWith realEnv (currentOs ()) app
    /// `systemConfigDirWith` for this machine. .NET only.
    let systemConfigDir (app: string) : string option = systemConfigDirWith realEnv (currentOs ()) app
#endif
