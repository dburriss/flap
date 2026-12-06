namespace Flap

/// Runtime completion: given the words typed so far, compute candidates. Pure (no I/O), so it
/// works under Fable and is trivial to test. The console edge lives in `Command.parse`.
module Complete =
    open CompletionModel

    /// Name of the environment variable that puts `Command.parse` into completion mode for this
    /// app: `<NAME>_COMPLETE`, upper-cased with every non-alphanumeric character replaced by `_`
    /// (`my-tool` -> `MY_TOOL_COMPLETE`). Per-app so a nested Flap app doesn't inherit it.
    let envVarName (cmd: Command) : string =
        let isAlnum (c: char) = (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')
        cmd.Name.ToUpperInvariant() |> String.map (fun c -> if isAlnum c then c else '_') |> fun s -> s + "_COMPLETE"

    /// Parse the shell name a generated script puts in the completion variable (case-insensitive).
    let tryParseShell (name: string) : Shell option =
        match name.Trim().ToLowerInvariant() with
        | "bash" -> Some Bash
        | "zsh" -> Some Zsh
        | "fish" -> Some Fish
        | "powershell" | "pwsh" -> Some PowerShell
        | "nushell" | "nu" -> Some Nushell
        | "elvish" | "elv" -> Some Elvish
        | _ -> None

    let private startsWith(prefix: string) (s: string) = s.StartsWith(prefix, System.StringComparison.Ordinal)

    let private plain (v: string) : Candidate = { Value = v; Help = None }

    /// The sub-context for a subcommand, inheriting this context's global args (mirrors `contexts`).
    let private descend (ctx: Ctx) (sub: Command) : Ctx =
        let inherited = ctx.Args |> List.filter (fun a -> a.Global)
        let inh = if sub.Passthrough then [] else inherited |> List.filter (fun g -> not (sub.Args |> List.exists (fun a -> a.Id = g.Id)))
        { ctx with CtxId = ctx.CtxId + "__" + ident sub.Name; Path = ctx.Path @ [ sub.Name ]; Cmd = sub; Args = sub.Args @ inh }

    /// An option that waits for its value as the next word.
    let private findOption (ctx: Ctx) (word: string) : Arg option =
        valueOptions ctx |> List.tryFind (fun a -> optNames a |> List.contains word)

    /// Any value-taking option, for completing the value in `--opt=val`.
    let private findOptionAny (ctx: Ctx) (word: string) : Arg option =
        anyValueOptions ctx |> List.tryFind (fun a -> optNames a |> List.contains word)

    let private findSub (ctx: Ctx) (word: string) : Command option =
        ctx.Cmd.Subcommands |> List.tryFind (fun s -> List.contains word (Help.commandNames s))

    /// Candidates for the value of `a`: the runtime completer if set (it receives the partial
    /// word and decides what to return), otherwise the visible `PossibleValues` (with their descriptions) filtered by prefix.
    /// Aliases are not offered, hidden values neither.
    let private valuesFor (mk: Arg -> string -> CompletionContext) (a: Arg) (cur: string) : Candidate list =
        match a.Completer with
        | Some f -> f (mk a cur)
        | None ->
            Arg.visibleValues a
            |> List.filter (fun pv -> Arg.startsWithValue a cur pv.Name)
            |> List.map (fun pv -> { Value = pv.Name; Help = pv.Help })

    /// The positional argument covering 0-based value slot `pos`, if any.
    let private positionalAt (ctx: Ctx) (pos: int) : Arg option =
        ctx.Args
        |> List.filter (fun a -> a.Index.IsSome)
        |> List.sortBy (fun a -> a.Index.Value)
        |> List.fold
            (fun (start, found) a ->
                let n = max 1 a.MaxValues
                let unb = n >= unbounded
                let found =
                    match found with
                    | Some _ -> found
                    | None when pos >= start && (unb || pos < start + n) -> Some a
                    | None -> None
                (if unb then start + 1 else start + n), found)
            (0, None)
        |> snd

    /// Walk the words before the one being completed, tracking the current command context, the
    /// number of positional values seen, an option still waiting for its value, and `--`.
    let private walk (ctx: Ctx) (words: string list) : Ctx * int * Arg option * bool =
        let step (ctx, pos, pending: Arg option, afterDd) (w: string) =
            match pending with
            // bash splits `--opt=val` into `--opt` `=` `val`: the `=` keeps waiting for the value
            | Some _ when w = "=" -> ctx, pos, pending, afterDd
            | Some _ -> ctx, pos, None, afterDd
            | None when afterDd -> ctx, pos + 1, None, afterDd
            | None when w = "--" -> ctx, pos, None, true
            | None when startsWith "--" w ->
                if w.Contains "=" then
                    ctx, pos, None, afterDd
                else
                    ctx, pos, findOption ctx w, afterDd
            | None when w.Length >= 2 && w.[0] = '-' ->
                // short option: `-m` waits for a value, `-mfast` carries it inline
                let pend = if w.Length = 2 then findOption ctx w else None
                ctx, pos, pend, afterDd
            | None ->
                match (if pos = 0 then findSub ctx w else None) with
                | Some sub -> descend ctx sub, 0, None, afterDd
                | None -> ctx, pos + 1, None, afterDd || ctx.Cmd.StopAtFirstPositional
        words |> List.fold step (ctx, 0, None, false)

    /// Join the `--opt` `=` `value` words bash splits a word into back into `--opt=value` (and `--opt=` when
    /// the value is still empty), so the parser sees what the user typed.
    let private joinEquals (words: string list) : string list =
        words
        |> List.fold
            (fun (acc: string list) w ->
                match acc with
                | prev :: rest when w = "=" && prev.StartsWith("-", System.StringComparison.Ordinal) && not (prev.Contains "=") ->
                    (prev + "=") :: rest
                | prev :: rest when prev.EndsWith("=", System.StringComparison.Ordinal) && prev.StartsWith("-", System.StringComparison.Ordinal) && prev.IndexOf '=' = prev.Length - 1 && w <> "=" ->
                    (prev + w) :: rest
                | _ -> w :: acc)
            []
        |> List.rev

    /// Completion candidates for `argv` (the words after the program name), with `env` for the best-effort
    /// parse a completer sees (`Arg.completerWith`). The last element is the word being completed (`""` when
    /// the cursor follows a space). Never fails on partial input.
    let candidatesWith (env: string -> string option) (argv: string list) (app: App) : Candidate list =
        let cmd = app.Command
        let root = List.head (all (Defaults.messagesOf app.Options) cmd)
        let prior, cur =
            match List.rev argv with
            | [] -> [], ""
            | last :: restRev -> List.rev restRev, last
        let ctx, pos, pending, afterDd = walk root prior
        // the words the completer's `Matches` is built from: the ones before the cursor, without the option
        // whose value is being completed
        let forParse =
            let words = joinEquals prior
            match pending with
            | Some _ -> (match List.rev words with _ :: rest -> List.rev rest | [] -> [])
            | None -> words
        let mk (a: Arg) (word: string) : CompletionContext =
            { Matches = Parser.parseLenient env app.Options cmd forParse
              Word = word
              ArgId = a.Id
              Path = List.tail ctx.Path }
        let valuesFor = valuesFor mk
        match pending with
        | Some a -> valuesFor a (if cur = "=" then "" else cur)
        | None ->
            if not afterDd && startsWith "--" cur && cur.Contains "=" then
                // `--opt=par`: complete the value part of the option
                let name = cur.Substring(0, cur.IndexOf '=')
                let part = cur.Substring(cur.IndexOf '=' + 1)
                match findOptionAny ctx name with
                | Some a -> valuesFor a part
                | None -> []
            elif not afterDd && startsWith "-" cur then
                flagsOf ctx |> List.filter (startsWith cur) |> List.map plain
            else
                let subs =
                    if pos = 0 && not afterDd then
                        subNames ctx.Cmd |> List.filter (startsWith cur) |> List.map plain
                    else
                        []
                let vals =
                    match positionalAt ctx pos with
                    | Some a -> valuesFor a cur
                    | None -> []
                subs @ vals

    /// Completion candidates for `argv` (see `candidatesWith`), without environment variables.
    let candidates (argv: string list) (app: App) : Candidate list = candidatesWith (fun _ -> None) argv app

    let private oneLine (s: string) =
        s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ").Trim()

    /// Format candidates for the shell's callback. bash: one value per line. Others:
    /// `value<TAB>description` per line (the description column is always present, possibly empty).
    let render (shell: Shell) (cs: Candidate list) : string =
        cs
        |> List.map (fun c ->
            let v = oneLine c.Value
            match shell with
            | Bash -> v + "\n"
            | Zsh
            | Fish
            | PowerShell
            | Nushell
            | Elvish -> v + "\t" + (c.Help |> Option.map oneLine |> Option.defaultValue "") + "\n")
        |> String.concat ""

    /// If `env` says this is a completion request (`<NAME>_COMPLETE=<shell>`), the text to print for
    /// `argv` (the words after the program name). Pure: apps that call `App.tryParse` directly
    /// use this before parsing; `App.parseIn` does it for you.
    let respond (env: string -> string option) (argv: string list) (app: App) : string option =
        env (envVarName app.Command)
        |> Option.bind tryParseShell
        |> Option.map (fun shell -> render shell (candidatesWith env argv app))
