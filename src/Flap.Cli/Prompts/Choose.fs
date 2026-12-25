/// The list prompts: `choose` and `filter`. The items are the arguments, or else the lines on stdin (stdin is
/// data, so the keys come from the terminal). The list is drawn on stderr and the answer is printed on stdout, one
/// item per line. With nobody to ask (no terminal, `--non-interactive`, `FLAP_NON_INTERACTIVE`, `CI`) the
/// `--default` is taken, or the run exits 3. There is no `--answers-from-stdin`: stdin is the item list.
module Flap.Cli.Prompts.Choose

open Flap
open Flap.Console
open Flap.Cli
open Flap.Cli.Prompts.Shared

// ---- options ----------------------------------------------------------------------------------------------

let private itemsArg : ArgKey<string> =
    Arg.create "items"
    |> Arg.positional 1
    |> Arg.manyValues
    |> Arg.valueName "ITEM"
    |> Arg.help "The items to choose from (default: the lines on stdin)"
    |> Arg.typed Value.string

let private headerArg (fallback: string) : ArgKey<string> =
    Arg.create "header"
    |> Arg.long "header"
    |> Arg.valueName "TEXT"
    |> Arg.defaultValue fallback
    |> Arg.help "The question shown above the list"
    |> Arg.typed Value.string

let private multiArg : Arg =
    Arg.create "multi"
    |> Arg.long "multi"
    |> Arg.flag
    |> Arg.help "Choose any number of items: Space toggles one, Enter confirms; each is printed on its own line"

let private limitArg : ArgKey<int> =
    Arg.create "limit"
    |> Arg.long "limit"
    |> Arg.valueName "N"
    |> Arg.validate (fun v ->
        match System.Int32.TryParse v with
        | true, n when n >= 1 -> Ok()
        | _ -> Error "must be a whole number of at least 1")
    |> Arg.help "With --multi, the most items that can be chosen"
    |> Arg.typed Value.int

let private heightArg : ArgKey<int> =
    Arg.create "height"
    |> Arg.long "height"
    |> Arg.valueName "N"
    |> Arg.validate (fun v ->
        match System.Int32.TryParse v with
        | true, n when n >= 1 -> Ok()
        | _ -> Error "must be a whole number of at least 1")
    |> Arg.help "How many rows of the list to show at once (default: 7)"
    |> Arg.typed Value.int

let private defaultArg : ArgKey<string> =
    Arg.create "default"
    |> Arg.long "default"
    |> Arg.append
    |> Arg.valueName "ITEM"
    |> Arg.help "The item the cursor starts on, and the answer with nobody to ask; with --multi, repeat it for each item that starts selected"
    |> Arg.typed Value.string

// ---- what was asked ---------------------------------------------------------------------------------------

/// What `flap choose` or `flap filter` was asked to do.
type Choose =
    { Items: string list
      Header: string
      Multi: bool
      Limit: int option
      Height: int option
      Defaults: string list
      Filter: bool
      Answers: Answers }

let private usage (message: string) : HandlerError = HandlerError.fail message |> HandlerError.withCode ExitCode.usage

/// The items to choose from: the arguments, else the lines on stdin (blank lines are not items). With no
/// arguments and a terminal on stdin, a usage error; with no items at all, a failure.
let private itemsOf (ports: Ports) (ctx: Context) : Result<string list, HandlerError> =
    let items =
        match Context.getAll itemsArg ctx with
        | [] when ports.StdinTty -> Error(usage "no items: give ITEM arguments or pipe lines on stdin")
        | [] -> Ok(Ports.readLines ports |> List.filter (fun l -> l.Trim() <> ""))
        | args -> Ok args
    match items with
    | Ok [] -> Error(HandlerError.fail "no items to choose from")
    | other -> other

let private map (filter: bool) (ctx: Context) (items: string list) : Choose =
    { Items = items
      Header = Context.get (headerArg (if filter then "Filter" else "Choose")) ctx
      Multi = Context.flag "multi" ctx
      Limit = Context.tryGet limitArg ctx
      Height = Context.tryGet heightArg ctx
      Defaults = Context.getAll defaultArg ctx
      Filter = filter
      Answers = answers ctx }

/// The usage errors of what was asked: a `--limit` without `--multi`, a `--default` that is not an item (or more
/// than one without `--multi`, or more than the `--limit`).
let check (cmd: Choose) : Result<unit, HandlerError> =
    match cmd.Defaults |> List.tryFind (fun d -> not (List.contains d cmd.Items)) with
    | _ when cmd.Limit.IsSome && not cmd.Multi -> Error(usage "--limit needs --multi")
    | Some d -> Error(usage ("--default '" + d + "' is not one of the items"))
    | None when not cmd.Multi && List.length cmd.Defaults > 1 -> Error(usage "more than one --default needs --multi")
    | None ->
        match cmd.Limit with
        | Some n when List.length (List.distinct cmd.Defaults) > n ->
            Error(usage ("more --default items than --limit " + string n))
        | _ -> Ok()

// ---- asking -----------------------------------------------------------------------------------------------

/// The multi machine with no more than `limit` items chosen: Space does not add an item past it (it still removes
/// one), and Ctrl+A, which would add every item, does nothing.
let withLimit (limit: int) (cfg: Ask.MultiSelect.Config<string>) (m: PromptMachine<Ask.MultiSelect.State, 'a>) : PromptMachine<Ask.MultiSelect.State, 'a> =
    { m with
        Update =
            fun key state ->
                let full = state.Chosen.Count >= limit
                match key with
                | Key.Ctrl 'a' -> PromptStep.Continue state
                | Key.Character ' ' when full ->
                    let under = Viewport.filter cfg.Label cfg.Items state.Query |> List.tryItem state.Cursor
                    match under with
                    | Some(i, _) when not (state.Chosen.Contains i) -> PromptStep.Continue state
                    | _ -> m.Update key state
                | _ -> m.Update key state }

let private noDefault<'a> () : Result<'a, string> = Error "no default"

/// Ask for one item: the keys, or with nobody to ask the `--default`.
let askOne (e: PromptEnv) (cmd: Choose) : Result<string, PromptError> =
    let first = cmd.Defaults |> List.tryHead |> Option.bind (fun d -> List.tryFindIndex ((=) d) cmd.Items)
    let cfg =
        Ask.Select.config cmd.Header id cmd.Items
        |> (match first with
            | Some i -> Ask.Select.withDefault i
            | None -> id)
        |> (match cmd.Height with
            | Some n -> Ask.Select.withPageSize n
            | None -> id)
        |> (if cmd.Filter then Ask.Select.withFilter else id)
    let machine =
        { Ask.Select.machine cfg with
            Fallback =
                fun () ->
                    match first with
                    | Some i -> Ok cmd.Items.[i]
                    | None -> noDefault () }
    Ask.run e machine

/// Ask for any number of items: the keys, or with nobody to ask the `--default` items (exit 3 when there are none).
let askMany (e: PromptEnv) (cmd: Choose) : Result<string list, PromptError> =
    let cfg =
        Ask.MultiSelect.config cmd.Header id cmd.Items
        |> Ask.MultiSelect.withSelected (fun item -> List.contains item cmd.Defaults)
        |> (match cmd.Height with
            | Some n -> Ask.MultiSelect.withPageSize n
            | None -> id)
        |> (if cmd.Filter then Ask.MultiSelect.withFilter else id)
    let machine = Ask.MultiSelect.machine cfg
    let machine =
        match cmd.Limit with
        | Some n -> withLimit n cfg machine
        | None -> machine
    let machine =
        { machine with
            Fallback =
                fun () ->
                    if List.isEmpty cmd.Defaults then
                        noDefault ()
                    else
                        machine.Fallback() }
    Ask.run e machine

let private run (filter: bool) (ports: Ports) (ctx: Context) : Result<int, HandlerError> =
    match itemsOf ports ctx with
    | Error e -> Error e
    | Ok items ->
        let cmd = map filter ctx items
        match check cmd with
        | Error e -> Error e
        | Ok() ->
            let screen = Env.ofContext ports ctx
            let e = env ports screen cmd.Answers
            let print (lines: string list) =
                for l in lines do
                    screen.Out.Write(l + "\n")
                ExitCode.ok
            let clear = clearing ctx
            if cmd.Multi then
                askMany e cmd |> erase clear e |> finish print
            else
                askOne e cmd |> erase clear e |> finish (fun item -> print [ item ])

let private command (filter: bool) (name: string) (about: string) (ports: Ports) : Command =
    Command.create name
    |> Command.about about
    |> Command.argKey itemsArg
    |> Command.argKey (headerArg (if filter then "Filter" else "Choose"))
    |> Command.arg multiArg
    |> Command.argKey limitArg
    |> Command.argKey heightArg
    |> Command.argKey defaultArg
    |> Command.arg failIfNoTtyAlone
    |> Command.arg clearArg
    |> Command.handlerResult (run filter ports)

/// `choose` and `filter`, in the order help lists them.
let commands (ports: Ports) : Command list =
    [ command false "choose" "Choose an item from a list (arguments, or lines on stdin) and print it" ports
      command true "filter" "Type to narrow a list (arguments, or lines on stdin), then choose and print an item" ports ]
