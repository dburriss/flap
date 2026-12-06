module Flap.Tests.FakePluginEnv

open System
open System.Collections.Generic
open Flap

/// An in-memory file system, environment and process table for the host side of plugins.
type Fake(os: Os, vars: (string * string) list) =
    let files = Dictionary<string, string * bool * FileStamp>()
    let captures = Dictionary<string, Result<string, string>>()
    let completions = Dictionary<string, Result<string, string>>()
    // What a process is started with, as a list: separate arguments, or the one command line.
    let flat (a: ProcessArgs) = match a with Arguments xs -> xs | RawCommandLine l -> [ l ]
    let sep = if os = Os.Windows then "\\" else "/"
    member val Captured = List<string * string list * TimeSpan>() with get
    /// The variables of each capture, in the same order as `Captured`.
    member val CapturedVars = List<(string * string) list>() with get
    member val Executed = List<string * string list * (string * string) list>() with get
    member val ExitCode = 0 with get, set
    member val Vars = Dictionary<string, string>(dict vars) with get
    member val Writes = List<string * string>() with get
    member val FailWrites = false with get, set
    member val HostBin: string option = Some "/usr/bin/app" with get, set

    /// An executable file.
    member f.Exe(path: string) = files.[path] <- ("", true, { Size = 10L; Modified = 1L })
    /// A file that is not executable.
    member f.File(path: string, content: string) = files.[path] <- (content, false, { Size = int64 content.Length; Modified = 1L })
    /// An executable file whose `--flap-describe` answer is `answer`.
    member f.Plugin(path: string, answer: Result<string, string>) =
        f.Exe path
        captures.[path] <- answer
    /// What the plugin prints when it is asked for completions (a capture with a `..._COMPLETE` variable).
    member f.Completes(path: string, answer: Result<string, string>) = completions.[path] <- answer
    member f.Restamp(path: string, size: int64, modified: int64) =
        let (c, x, _) = files.[path]
        files.[path] <- (c, x, { Size = size; Modified = modified })
    member f.Content(path: string) = files.TryGetValue path |> function | true, (c, _, _) -> Some c | _ -> None

    member f.Env: PluginEnv =
        { Env = fun k -> match f.Vars.TryGetValue k with | true, v -> Some v | _ -> None
          ListDir =
            fun dir ->
                let prefix = dir.TrimEnd('/', '\\') + sep
                files.Keys
                |> Seq.filter (fun p -> p.StartsWith prefix)
                |> Seq.map (fun p -> p.Substring(prefix.Length).Split([| '/'; '\\' |]).[0])
                |> Seq.distinct
                |> List.ofSeq
          IsExecutable = fun p -> files.TryGetValue p |> function | true, (_, x, _) -> x | _ -> false
          Stat = fun p -> files.TryGetValue p |> function | true, (_, _, s) -> Some s | _ -> None
          ReadFile = fun p -> files.TryGetValue p |> function | true, (c, _, _) -> Some c | _ -> None
          WriteFile =
            fun p c ->
                if f.FailWrites then failwith "disk full"
                f.Writes.Add((p, c))
                files.[p] <- (c, false, { Size = int64 c.Length; Modified = 2L })
          Exec = fun p a e -> f.Executed.Add((p, flat a, e)); f.ExitCode
          ExecTask = None
          Capture =
            fun p a v t ->
                f.Captured.Add((p, flat a, t))
                f.CapturedVars.Add v
                let table = if v |> List.exists (fun (k, _) -> k.EndsWith "_COMPLETE") then completions else captures
                // A script runs as `cmd.exe` with its path inside the command line.
                let key =
                    match a with
                    | RawCommandLine line -> table.Keys |> Seq.tryFind (fun k -> line.Contains("\"" + k + "\"")) |> Option.defaultValue p
                    | _ -> p
                match table.TryGetValue key with
                | true, r -> r
                | _ -> Error "no answer"
          HostBin = f.HostBin
          Os = os }

/// A describe answer: the envelope of a plugin `name` of host `host`.
let envelope (host: string) (name: string) (about: string) =
    let cmd =
        Command.create name
        |> Command.about about
        |> Command.version "1.0.0"
        |> Command.subcommand (Command.create "deploy" |> Command.about "Deploy now" |> Command.arg (Arg.create "target" |> Arg.positional 1 |> Arg.required))
        |> Command.plugin host
    match Command.tryParse [ "--flap-describe" ] cmd with
    | Error(DisplayOutput t) -> t
    | _ -> failwith "no envelope"
