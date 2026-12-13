/// Fake ports for the demo: settings and documents in memory, a fake plugin environment, terminals that record.
module Flap.Demo.Tests.Fakes

open System.Text
open System.Collections.Generic
open Flap
open Flap.Console
open Flap.Tests.FakePluginEnv
open Demo.Domain
open Demo.Cli

let home = "/home/ada"
let managed = home + "/.local/share/flap-demo/plugins"

type World() =
    let saved = ref Settings.empty
    let status = StringBuilder()
    let prompt = StringBuilder()
    member val Files = Dictionary<string, string>() with get
    member val Stdin = "" with get, set
    member val Keys: Key list = [] with get, set
    member val Interactive = false with get, set
    member val SaveFails = false with get, set
    member val Plugins = Fake(Os.Linux, [ "HOME", home ]) with get
    member val Installers: Installer list = [] with get, set
    member _.Saved with get () = saved.Value and set v = saved.Value <- v
    member _.StatusText = status.ToString()
    member _.PromptText = prompt.ToString()

    member w.Deps: Deps =
        let terminal (sb: StringBuilder) (tty: bool) =
            { Terminal.stderr () with
                Write = (fun s -> sb.Append s |> ignore)
                IsTty = tty
                SupportsColour = false
                ColourLevel = NoColour
                Glyphs = GlyphSet.Unicode
                OnResize = Terminal.noResize }
            |> Terminal.withSize 60 24
        { Settings =
            { Load = fun () -> saved.Value
              Save = fun s -> if w.SaveFails then Error "read-only" else (saved.Value <- s; Ok()) }
          Documents =
            { Read = fun path -> match w.Files.TryGetValue path with | true, t -> Ok t | _ -> Error "no such file"
              ReadStdin = fun () -> Ok w.Stdin }
          PluginEnv = w.Plugins.Env
          Installers = w.Installers
          Prompt = Ask.env (terminal prompt w.Interactive) (TerminalInput.scripted w.Interactive w.Keys [])
          Status = terminal status false }

    member w.App = Cli.root w.Deps

/// An installer standing in for one of `Flap.Plugins.Dotnet`'s: it recognises `prefix` and writes an executable
/// into the plugin's folder, or fails with `failWith`.
let fakeInstaller (id: string) (prefix: string) (failWith: string option) : Installer =
    Installer.create id ("fake " + id) (fun s -> s.StartsWith prefix) (fun env req ->
        match failWith with
        | Some reason -> Error reason
        | None ->
            let path = req.Folder + "/" + req.FileName
            env.WriteFile path "#!/bin/sh"
            env.MakeExecutable path
            Ok(Fetched.create path req.Source |> Fetched.withVersion (defaultArg req.Pin "1.0.0")))
    |> Installer.withPin

let fakeInstallers =
    [ fakeInstaller "nuget" "nuget:" None; fakeInstaller "gh" "ghcli:" None; fakeInstaller "github" "gh:" None ]
