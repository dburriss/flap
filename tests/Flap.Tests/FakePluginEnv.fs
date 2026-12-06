module Flap.Tests.FakePluginEnv

open System
open System.Collections.Generic
open Flap

/// An in-memory file system, environment and process table for the host side of plugins.
type Fake(os: Os, vars: (string * string) list) =
    let files = Dictionary<string, string * bool * FileStamp>()
    let captures = Dictionary<string, Result<string, string>>()
    let sep = if os = Os.Windows then "\\" else "/"
    member val Captured = List<string * string list * TimeSpan>() with get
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
          Exec = fun p a e -> f.Executed.Add((p, a, e)); f.ExitCode
          ExecTask = None
          Capture =
            fun p a t ->
                f.Captured.Add((p, a, t))
                match captures.TryGetValue p with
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
