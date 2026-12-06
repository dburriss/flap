namespace Flap.Testing

open System
open System.IO
open System.Text
open Flap

/// Case files, in the style of clap's trycmd: one file holds a command line and what it should print.
///
///     $ greet --name Ada -v
///     ? 0
///     --- stdout
///     Hello, Ada!
///
/// The file starts with `$ ` and the command line (the program name first, then the arguments, quoted like in a
/// shell). The rest is the expected output; it is compared with a real run, and rewritten with
/// `FLAP_UPDATE_SNAPSHOTS=1` (so you can write only the `$` line and let the tool fill in the rest). Put
/// hand-written cases in a folder of their own: `Snapshot.errors` owns `errors/`.
module Cases =

    /// Split a command line the way a shell would: spaces separate words; single quotes keep everything,
    /// double quotes keep everything but `\"` and `\\`, and a backslash escapes the next character.
    let tokenize (line: string) : string list =
        let words = ResizeArray<string>()
        let cur = StringBuilder()
        let started = ref false
        let quote = ref ' '
        let flush () =
            if started.Value then words.Add(cur.ToString())
            cur.Clear() |> ignore
            started.Value <- false
        let mutable i = 0
        while i < line.Length do
            let c = line.[i]
            if quote.Value = '\'' then
                if c = '\'' then quote.Value <- ' ' else cur.Append c |> ignore
            elif quote.Value = '"' then
                if c = '"' then
                    quote.Value <- ' '
                elif c = '\\' && i + 1 < line.Length && (line.[i + 1] = '"' || line.[i + 1] = '\\') then
                    i <- i + 1
                    cur.Append line.[i] |> ignore
                else
                    cur.Append c |> ignore
            elif c = '\'' || c = '"' then
                quote.Value <- c
                started.Value <- true
            elif c = '\\' && i + 1 < line.Length then
                i <- i + 1
                cur.Append line.[i] |> ignore
                started.Value <- true
            elif Char.IsWhiteSpace c then
                flush ()
            else
                cur.Append c |> ignore
                started.Value <- true
            i <- i + 1
        flush ()
        List.ofSeq words

    /// The arguments of a case file's command line: the text after `$ `, without the program name. `None` when the
    /// file does not start with `$ `.
    let tryArgs (program: string) (text: string) : string list option =
        let first = (text.Replace("\r\n", "\n").Split('\n')).[0]
        if first.StartsWith("$ ", StringComparison.Ordinal) then
            match tokenize (first.Substring 2) with
            | p :: rest when p = program -> Some rest
            | all -> Some all
        else
            None

    /// Run every `*.cli` file under `dir` (a folder inside the snapshot folder) and compare what it prints with
    /// what the file says. Every failing case is reported.
    let check (o: SnapshotOptions) (cli: CliOptions) (app: App) (dir: string) : Result<unit, string> =
        let full = Path.Combine(o.Dir, dir)
        let files =
            if Directory.Exists full then
                Directory.GetFiles(full, "*.cli", SearchOption.AllDirectories) |> Array.sort |> Array.toList
            else
                []
        if files.IsEmpty then
            Error("no case files (*.cli) in '" + full + "'")
        else
            let root = Path.GetFullPath(o.Dir).TrimEnd('/', '\\')
            let errors =
                files
                |> List.choose (fun f ->
                    let name = Path.GetFullPath(f).Substring(root.Length).TrimStart('/', '\\').Replace('\\', '/')
                    match tryArgs app.Command.Name (File.ReadAllText f) with
                    | None -> Some("case '" + name + "' must start with '$ ' and the command line")
                    | Some argv ->
                        match Snapshot.check o name (Snapshot.transcript app.Command.Name argv (Cli.run cli argv app)) with
                        | Ok() -> None
                        | Error m -> Some m)
            match errors with
            | [] -> Ok()
            | errs -> Error(String.concat "\n\n" errs)

    /// `check`, raising `SnapshotMismatch` on a failure.
    let verify (o: SnapshotOptions) (cli: CliOptions) (app: App) (dir: string) : unit =
        match check o cli app dir with
        | Ok() -> ()
        | Error m -> raise (SnapshotMismatch m)
