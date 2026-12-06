namespace Flap.Testing

open System
open System.IO
open System.Text
open Flap
open Flap.Console

/// Raised when a snapshot does not match, is missing or is stale. The message holds the diff, so any test
/// framework shows it as the failure.
type SnapshotMismatch(message: string) =
    inherit Exception(message)

/// How colour is stored in a snapshot file.
type SnapshotColour =
    /// Escape sequences removed (the default): a snapshot does not change when a colour does.
    | Plain
    /// Escape sequences written as visible markers (`\e[1;31m`), so a themed snapshot can be reviewed.
    | Escaped

type SnapshotOptions =
    { /// The folder the snapshot files live in.
      Dir: string
      /// Write the snapshots instead of comparing (set by `FLAP_UPDATE_SNAPSHOTS`).
      Update: bool
      Colour: SnapshotColour }

type private Edit =
    | Keep of string
    | Del of string
    | Add of string

/// Compare text with files on disk, and rewrite the files when `FLAP_UPDATE_SNAPSHOTS=1`. Snapshots are plain
/// text, line endings normalised, ending in a newline, so they diff well in a pull request.
module Snapshot =

    /// The environment variable that turns comparing into writing.
    [<Literal>]
    let UpdateVariable = "FLAP_UPDATE_SNAPSHOTS"

    /// Whether the value of `FLAP_UPDATE_SNAPSHOTS` asks for an update: set, and not empty, `0` or `false`.
    let updateOf (value: string) : bool =
        match value with
        | null
        | ""
        | "0"
        | "false" -> false
        | _ -> true

    /// Snapshots in `dir`, plain colour; updating when `FLAP_UPDATE_SNAPSHOTS` is set (not empty, not `0`).
    let options (dir: string) : SnapshotOptions =
        { Dir = dir; Update = updateOf (Environment.GetEnvironmentVariable UpdateVariable); Colour = Plain }

    /// Write (`true`) or compare (`false`), whatever the environment says.
    let withUpdate (update: bool) (o: SnapshotOptions) : SnapshotOptions = { o with Update = update }

    /// Store colour as `Plain` or `Escaped` markers.
    let withColour (colour: SnapshotColour) (o: SnapshotOptions) : SnapshotOptions = { o with Colour = colour }

    let private lf (s: string) = s.Replace("\r\n", "\n")

    /// The stored form of `text`: colour handled as `o.Colour` says, `\n` line endings, one trailing newline.
    let render (o: SnapshotOptions) (text: string) : string =
        let t =
            match o.Colour with
            | Plain -> text |> Ansi.settle |> Ansi.toPlain |> lf
            | Escaped -> (lf text).Replace("\r", "\\r").Replace("\u001b", "\\e")
        if t = "" || t.EndsWith("\n", StringComparison.Ordinal) then t else t + "\n"

    // The lines that differ, with `context` unchanged lines around them.
    let private edits (a: string[]) (b: string[]) : Edit list =
        let n, m = a.Length, b.Length
        let l : int[,] = Array2D.zeroCreate (n + 1) (m + 1)
        for i in n - 1 .. -1 .. 0 do
            for j in m - 1 .. -1 .. 0 do
                l.[i, j] <- if a.[i] = b.[j] then l.[i + 1, j + 1] + 1 else max l.[i + 1, j] l.[i, j + 1]
        let rec go i j acc =
            if i = n && j = m then
                List.rev acc
            elif i < n && j < m && a.[i] = b.[j] then
                go (i + 1) (j + 1) (Keep a.[i] :: acc)
            elif i < n && (j = m || l.[i + 1, j] >= l.[i, j + 1]) then
                go (i + 1) j (Del a.[i] :: acc)
            else
                go i (j + 1) (Add b.[j] :: acc)
        go 0 0 []

    let private lines (s: string) : string[] =
        if s = "" then [||] else (s.TrimEnd('\n')).Split('\n')

    /// A readable line diff of two texts: `-` for a line only in `expected`, `+` for one only in `actual`, three
    /// unchanged lines of context around each change, `@@ line N @@` where a block starts.
    let diff (expected: string) (actual: string) : string =
        let a, b = lines expected, lines actual
        if int64 a.Length * int64 b.Length > 4000000L then
            let first = Seq.zip a b |> Seq.tryFindIndex (fun (x, y) -> x <> y) |> Option.defaultValue (min a.Length b.Length)
            "texts differ from line " + string (first + 1) + " (too long for a full diff)"
        else
            let es = edits a b |> List.toArray
            let context = 3
            let changed = es |> Array.map (fun e -> match e with Keep _ -> false | _ -> true)
            let show =
                Array.init es.Length (fun i ->
                    let lo = max 0 (i - context)
                    let hi = min (es.Length - 1) (i + context)
                    seq { lo .. hi } |> Seq.exists (fun k -> changed.[k]))
            let sb = StringBuilder()
            let mutable oldLine = 1
            let mutable gap = true
            for i in 0 .. es.Length - 1 do
                if show.[i] then
                    if gap then
                        sb.Append("@@ line ").Append(oldLine).Append(" @@\n") |> ignore
                        gap <- false
                    match es.[i] with
                    | Keep s -> sb.Append("  ").Append(s).Append('\n') |> ignore
                    | Del s -> sb.Append("- ").Append(s).Append('\n') |> ignore
                    | Add s -> sb.Append("+ ").Append(s).Append('\n') |> ignore
                else
                    gap <- true
                match es.[i] with
                | Add _ -> ()
                | _ -> oldLine <- oldLine + 1
            sb.ToString().TrimEnd('\n')

    let private pathOf (o: SnapshotOptions) (name: string) = Path.Combine(o.Dir, name)

    let private write (path: string) (text: string) =
        let dir = Path.GetDirectoryName path
        if not (String.IsNullOrEmpty dir) then Directory.CreateDirectory dir |> ignore
        File.WriteAllText(path, text, UTF8Encoding false)

    /// Compare `actual` with the file `name` in the snapshot folder. When updating, the file is written and the
    /// result is `Ok`. Otherwise a missing file or a difference is an `Error` with the diff.
    let check (o: SnapshotOptions) (name: string) (actual: string) : Result<unit, string> =
        let path = pathOf o name
        let text = render o actual
        let existing = if File.Exists path then Some(lf (File.ReadAllText path)) else None
        if o.Update then
            if existing <> Some text then write path text
            Ok()
        else
            match existing with
            | Some e when e = text -> Ok()
            | Some e -> Error("snapshot '" + name + "' differs (- snapshot, + actual); run with " + UpdateVariable + "=1 to accept:\n" + diff e text)
            | None ->
                Error("snapshot '" + name + "' does not exist; run with " + UpdateVariable + "=1 to create it. It would hold:\n" + diff "" text)

    let private raiseOn (r: Result<unit, string>) =
        match r with
        | Ok() -> ()
        | Error m -> raise (SnapshotMismatch m)

    /// `check`, raising `SnapshotMismatch` (with the diff as its message) on a failure.
    let verify (o: SnapshotOptions) (name: string) (actual: string) : unit = check o name actual |> raiseOn

    let private relative (root: string) (path: string) : string =
        let r = Path.GetFullPath(root).TrimEnd('/', '\\')
        let p = Path.GetFullPath path
        p.Substring(r.Length).TrimStart('/', '\\').Replace('\\', '/')

    /// Check a generated set of snapshots under `subdir` (`items` are `(file name, text)` with names relative to
    /// the snapshot folder, `subdir/` included). A file under `subdir` that is no longer generated is stale: an
    /// `Error`, or deleted when updating. Every problem is reported, not only the first.
    let checkAll (o: SnapshotOptions) (subdir: string) (items: (string * string) list) : Result<unit, string> =
        let results = items |> List.map (fun (n, t) -> check o n t)
        let known = items |> List.map fst |> Set.ofList
        let dir = pathOf o subdir
        let stale =
            if Directory.Exists dir then
                Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
                |> Array.map (relative o.Dir)
                |> Array.filter (fun f -> not (known.Contains f))
                |> Array.sort
                |> Array.toList
            else
                []
        let staleResults =
            stale
            |> List.map (fun f ->
                if o.Update then
                    File.Delete(pathOf o f)
                    Ok()
                else
                    Error("snapshot '" + f + "' is stale (nothing generates it any more); run with " + UpdateVariable + "=1 to delete it"))
        match (results @ staleResults) |> List.choose (fun r -> match r with Error m -> Some m | Ok() -> None) with
        | [] -> Ok()
        | errs -> Error(String.concat "\n\n" errs)

    /// `checkAll`, raising `SnapshotMismatch` on a failure.
    let verifyAll (o: SnapshotOptions) (subdir: string) (items: (string * string) list) : unit = checkAll o subdir items |> raiseOn

    // The command paths of a tree, root first, hidden commands left out.
    let rec private paths (prefix: string list) (c: Command) : string list list =
        prefix :: (c.Subcommands |> List.filter (fun (s: Command) -> not s.HiddenCommand) |> List.collect (fun s -> paths (prefix @ [ s.Name ]) s))

    let private stem (cmd: Command) (path: string list) = String.concat "-" (cmd.Name :: path)

    let private quote (a: string) : string =
        if a <> "" && a |> Seq.forall (fun c -> Char.IsLetterOrDigit c || "-_./=:,@+%".IndexOf c >= 0) then
            a
        else
            "'" + a.Replace("'", "'\\''") + "'"

    let private section (title: string) (text: string) : string =
        if text = "" then "" else "--- " + title + "\n" + (if text.EndsWith("\n", StringComparison.Ordinal) then text else text + "\n")

    /// A run written as text, the form of a case file: the command line after `$ `, the exit code after `? `, then
    /// `--- stdout` and `--- stderr` sections (left out when empty).
    let transcript (program: string) (argv: string list) (r: CliResult) : string =
        "$ " + String.concat " " (program :: List.map quote argv) + "\n? " + string r.ExitCode + "\n"
        + section "stdout" r.Stdout
        + section "stderr" r.Stderr

    /// The help snapshots of a tree as `(file name, text)`: `help/<command>.short.txt` (`-h`) and
    /// `help/<command>.long.txt` (`--help`) for every visible command, root first.
    let helpFiles (cli: CliOptions) (app: App) : (string * string) list =
        [ for p in paths [] app.Command do
              for flag, kind in [ "-h", "short"; "--help", "long" ] do
                  let r = Cli.run cli (p @ [ flag ]) app
                  yield "help/" + stem app.Command p + "." + kind + ".txt", (if r.ExitCode = 0 then r.Stdout else r.Stdout + r.Stderr) ]

    /// Snapshot `-h` and `--help` of every visible command in the tree (see `helpFiles`).
    let help (o: SnapshotOptions) (cli: CliOptions) (app: App) : unit = verifyAll o "help" (helpFiles cli app)

    /// A snapshot per `(name, argv)` case under `subdir`, as `<subdir>/<name>.cli` transcripts.
    let runFiles (subdir: string) (cli: CliOptions) (app: App) (cases: (string * string list) list) : (string * string) list =
        cases |> List.map (fun (name, argv) -> subdir + "/" + name + ".cli", transcript app.Command.Name argv (Cli.run cli argv app))

    /// Snapshot what the command prints and exits with for each `(name, argv)` case: `errors/<name>.cli`.
    let errors (o: SnapshotOptions) (cli: CliOptions) (app: App) (cases: (string * string list) list) : unit =
        verifyAll o "errors" (runFiles "errors" cli app cases)

    /// The completion scripts of every shell as `(file name, text)`: `completions/bash.txt` and so on.
    let completionFiles (app: App) : (string * string) list =
        [ Bash, "bash"; Zsh, "zsh"; Fish, "fish"; PowerShell, "powershell"; Nushell, "nushell"; Elvish, "elvish" ]
        |> List.map (fun (shell, n) -> "completions/" + n + ".txt", Completions.generate shell app)

    /// Snapshot the completion script of every shell.
    let completions (o: SnapshotOptions) (app: App) : unit = verifyAll o "completions" (completionFiles app)

    /// The generated docs as `(file name, text)`: the man pages (`docs/man/<page>`), one Markdown document
    /// (`docs/<name>.md`) and the JSON spec (`docs/<name>.json`). The man date is an input, so it is fixed.
    let docFiles (man: ManOptions) (app: App) : (string * string) list =
        (Docs.manPages man app |> List.map (fun (f, t) -> "docs/man/" + f, t))
        @ [ "docs/" + app.Command.Name + ".md", Docs.markdown MarkdownOptions.create app
            "docs/" + app.Command.Name + ".json", Docs.spec SpecOptions.create app ]

    /// Snapshot the generated man pages, Markdown and JSON spec.
    let docs (o: SnapshotOptions) (man: ManOptions) (app: App) : unit = verifyAll o "docs" (docFiles man app)
