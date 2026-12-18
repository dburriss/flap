namespace Flap.Plugins.Dotnet

open System
open Flap

/// Installing a plugin from a NuGet package that is a .NET tool: `app plugin install nuget:Acme.Tool`.
module NuGet =

    /// What the installer needs from the outside, so a test replaces it. See `NuGet.defaults`.
    type Options =
        { /// The program that runs `tool update` and `tool uninstall`: `dotnet`, or the full path of one.
          Dotnet: string
          /// The feed a source without one is read from, and the one recorded for it.
          DefaultFeed: string }

    /// The `dotnet` on the PATH and nuget.org.
    let defaults : Options =
        { Dotnet = "dotnet"; DefaultFeed = "https://api.nuget.org/v3/index.json" }

    // ---- the source: nuget:<PackageId>[@<feed>] ----

    let private prefix = "nuget:"

    // Text that ends up as a value of a `dotnet` option or as its argument: never empty, never with whitespace and
    // never starting with `-`, so it cannot be read as an option.
    let internal safe (text: string) : bool =
        text <> "" && not (text.StartsWith "-") && not (text |> Seq.exists Char.IsWhiteSpace)

    /// `nuget:Acme.Tool` or `nuget:Acme.Tool@feed` as (package id, feed); `None` for anything else, an id that is
    /// empty, has whitespace or starts with `-`, or a feed that is empty, has whitespace or starts with `-`.
    let internal parseSource (source: string) : (string * string option) option =
        if source.StartsWith(prefix, StringComparison.Ordinal) then
            let rest = source.Substring prefix.Length
            // A package ID has no `@`, so the first one starts the feed (which may have its own, `user@host`).
            match rest.IndexOf '@' with
            | -1 -> if safe rest then Some(rest, None) else None
            | i ->
                let id, feed = rest.Substring(0, i), rest.Substring(i + 1)
                if safe id && safe feed then Some(id, Some feed) else None
        else
            None

    let private notNuGet (source: string) =
        $"'{source}' is not nuget:<PackageId> or nuget:<PackageId>@<feed>"

    // ---- what `dotnet tool list --tool-path` says ----

    /// A line of `dotnet tool list`: the package id, its version and the commands it installed.
    type internal Listed = { Package: string; Version: string; Commands: string list }

    /// The rows under the dashes of the table (`Package Id  Version  Commands`). The header is not read, so a
    /// translated one does no harm.
    let internal parseToolList (text: string) : Listed list =
        let lines = text.Split '\n' |> Array.map (fun l -> l.TrimEnd '\r') |> List.ofArray
        match lines |> List.skipWhile (fun l -> not (l.StartsWith "---")) with
        | [] | [ _ ] -> []
        | _ :: rows ->
            rows
            |> List.choose (fun row ->
                match row.Split([| ' '; '\t' |], StringSplitOptions.RemoveEmptyEntries) |> List.ofArray with
                | package :: version :: commands ->
                    let commands =
                        (String.concat " " commands).Split(',')
                        |> Array.map (fun c -> c.Trim())
                        |> Array.filter (fun c -> c <> "")
                        |> List.ofArray
                    Some { Package = package; Version = version; Commands = commands }
                | _ -> None)

    /// The command that runs the plugin: the one named like the package, or else the first.
    let internal chooseCommand (package: string) (commands: string list) : string option =
        commands
        |> List.tryFind (fun c -> String.Equals(c, package, StringComparison.OrdinalIgnoreCase))
        |> Option.orElse (List.tryHead commands)

    // ---- the real thing ----

    let private join (os: Os) (dir: string) (file: string) : string =
        dir.TrimEnd([| '/'; '\\' |]) + (if os = Os.Windows then "\\" else "/") + file

    // Run `dotnet` with its output shown (it is the user's restore: it may take a while and may say why it failed).
    let private run (o: Options) (env: PluginEnv) (what: string) (args: string list) : Result<unit, string> =
        try
            match env.Exec o.Dotnet (Arguments args) [] with
            | 0 -> Ok()
            | code -> Error $"'dotnet {what}' failed with exit code {code} (see its output above)"
        with ex ->
            Error $"could not run '{o.Dotnet}': {ex.Message} (is the .NET SDK installed and on the PATH?)"

    let private listTimeout = TimeSpan.FromMinutes 1.0

    /// The installer for `nuget:<PackageId>[@<feed>]`: it runs `dotnet tool update --tool-path <folder>` for the
    /// package (at `--pin` as its `--version`), so the .NET tool's shim lands in the plugin's folder, and the plugin
    /// is that shim, whatever the tool's command is called. The plugin is named after the package id, lower case with
    /// `.` as `-` (`Acme.Tool` is `acme-tool`). `upgrade` updates the package again (to the pinned version, if any);
    /// `remove` runs `dotnet tool uninstall`. The feed is added to the package sources unless it is the default one.
    /// List it before `Installer.localFile` in `PluginHostOptions.installers`.
    let installer (o: Options) : Installer =
        let plan (_: PluginEnv) (source: string) : Result<InstallPlan, string> =
            match parseSource source with
            | None -> Error(notNuGet source)
            | Some(id, feed) ->
                let feed = defaultArg feed o.DefaultFeed
                Ok { Name = id.ToLowerInvariant().Replace(".", "-"); Source = $"{prefix}{id}@{feed}" }
        let fetch (env: PluginEnv) (req: FetchRequest) : Result<Fetched, string> =
            match parseSource req.Source with
            | None -> Error(notNuGet req.Source)
            | Some _ when req.Pin |> Option.exists (safe >> not) ->
                Error $"'{req.Pin.Value}' is not a package version"
            | Some(id, feed) ->
                let feed = defaultArg feed o.DefaultFeed
                let args =
                    [ "tool"; "update"; "--tool-path"; req.Folder; id ]
                    @ (match req.Pin with Some v -> [ "--version"; v ] | None -> [])
                    @ (if feed = o.DefaultFeed then [] else [ "--add-source"; feed ])
                run o env "tool update" args
                |> Result.bind (fun () ->
                    try
                        env.Capture o.Dotnet (Arguments [ "tool"; "list"; "--tool-path"; req.Folder ]) [] listTimeout
                    with ex ->
                        Error ex.Message
                    |> Result.mapError (fun e -> $"cannot list the tool installed in {req.Folder}: {e}"))
                |> Result.bind (fun text ->
                    match parseToolList text |> List.tryFind (fun l -> String.Equals(l.Package, id, StringComparison.OrdinalIgnoreCase)) with
                    | None -> Error $"'{id}' is not among the tools installed in {req.Folder}"
                    | Some listed ->
                        match chooseCommand id listed.Commands with
                        | None -> Error $"'{id}' installed no command"
                        | Some command ->
                            let path = join env.Os req.Folder (if env.Os = Os.Windows then command + ".exe" else command)
                            if env.IsExecutable path then
                                Fetched.create path $"{prefix}{id}@{feed}"
                                |> Fetched.withVersion listed.Version
                                |> Fetched.withState [ "feed", feed; "package", id; "command", command ]
                                |> Ok
                            else
                                Error $"the tool '{id}' installed no file {path}")
        let remove (env: PluginEnv) (p: InstalledPlugin) : Result<unit, string> =
            let package =
                match p.State |> List.tryFind (fun (k, _) -> k = "package") with
                | Some(_, id) -> Some id
                | None -> parseSource p.Source |> Option.map fst
            match package with
            | None -> Error(notNuGet p.Source)
            | Some id -> run o env "tool uninstall" [ "tool"; "uninstall"; "--tool-path"; p.Folder; id ]
        Installer.create "nuget" "NuGet package" (fun source -> source.StartsWith(prefix, StringComparison.Ordinal)) fetch
        |> Installer.withPin
        |> Installer.withPlan plan
        |> Installer.withUninstall remove

    /// `NuGet.installer NuGet.defaults`.
    let nuget : Installer = installer defaults
