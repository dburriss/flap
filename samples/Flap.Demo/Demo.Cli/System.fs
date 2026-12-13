namespace Demo.Cli

open System
open System.IO
open Flap
open Flap.Console
open Flap.Plugins.Dotnet
open Demo.Domain

/// Infrastructure: the real ports. Settings are `theme=<name>` lines in `<config dir>/flap-demo/settings`
/// (`~/.config/flap-demo` or `$XDG_CONFIG_HOME/flap-demo`; `%APPDATA%\flap-demo` on Windows).
module DemoSystem =

    let private settingsPath () : string option =
        Dirs.configDir Host.Name |> Option.map (fun dir -> Path.Combine(dir, "settings"))

    let private parse (text: string) : Settings =
        text.Split('\n')
        |> Array.fold
            (fun (s: Settings) line ->
                match line.Trim().Split('=', 2) with
                | [| "theme"; v |] when v.Trim() <> "" -> { s with Theme = Some(v.Trim()) }
                | _ -> s)
            Settings.empty

    let private format (s: Settings) : string =
        match s.Theme with
        | Some t -> "theme=" + t + "\n"
        | None -> ""

    let settings: SettingsStore =
        { Load =
            fun () ->
                match settingsPath () with
                | Some path when File.Exists path -> (try parse (File.ReadAllText path) with _ -> Settings.empty)
                | _ -> Settings.empty
          Save =
            fun s ->
                match settingsPath () with
                | None -> Error "there is no home directory to keep them in"
                | Some path ->
                    try
                        Directory.CreateDirectory(Path.GetDirectoryName path) |> ignore
                        File.WriteAllText(path, format s)
                        Ok()
                    with ex ->
                        Error ex.Message }

    let documents: Documents =
        { Read =
            fun path ->
                try
                    Ok(File.ReadAllText path)
                with
                | :? FileNotFoundException
                | :? DirectoryNotFoundException -> Error "no such file"
                | ex -> Error ex.Message
          ReadStdin =
            fun () ->
                try
                    Ok(Console.In.ReadToEnd())
                with ex ->
                    Error ex.Message }

    /// The installers `plugin install` and `setup` use: `nuget:`, `ghcli:`, `gh:`, then a local file.
    let installers: Installer list = [ NuGet.nuget; GitHubCli.gh; GitHub.github; Installer.localFile ]

    let deps () : Deps =
        { Settings = settings
          Documents = documents
          PluginEnv = PluginEnv.system ()
          Installers = installers
          Prompt = Ask.system ()
          Status = Terminal.stderr () }
