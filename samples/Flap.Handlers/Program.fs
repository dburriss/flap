/// Handlers on top of parsing: sync and async handlers, errors with exit codes, Ctrl+C cancellation.
/// Try it:
///   handlers hello --name Ada       (or just `handlers --name Ada`: hello is the default command)
///   handlers hello --who Ada         (deprecated alias: warns on stderr, still works)
///   handlers wait --seconds 30        (press Ctrl+C once: it stops with code 130)
///   handlers fail                     (error: ..., exit code 74)
///   handlers -v hello                 (a before hook and a timing middleware log to stderr)
///   handlers report --width 30        (a table, drawn with Flap.Console)
module Handlers.Program

open Flap

let hello =
    let name =
        Arg.create "name"
        |> Arg.short 'n'
        |> Arg.long "name"
        // `--who` still works, but warns on stderr: `warning: alias '--who' of '--name' is deprecated: ...`.
        |> Arg.deprecatedAlias "who" "renamed to --name"
        |> Arg.defaultValue "world"
        |> Arg.typed Value.string
    Command.create "hello"
    |> Command.about "Say hello"
    |> Command.argKey name
    |> Command.handler (fun ctx ->
        ctx.Out("hello, " + Context.get name ctx + "\n")
        0)

let wait =
    let seconds = Arg.create "seconds" |> Arg.long "seconds" |> Arg.defaultValue "5" |> Arg.typed Value.int
    Command.create "wait"
    |> Command.about "Wait, and stop cleanly on Ctrl+C"
    |> Command.argKey seconds
    |> Command.handlerAsync (fun ctx ->
        async {
            ctx.Out "waiting (Ctrl+C to stop)\n"
            // Async.Sleep honours the token the handler was started with.
            do! Async.Sleep(Context.get seconds ctx * 1000)
            ctx.Out "done\n"
            return 0
        })

let report =
    let width = Arg.create "width" |> Arg.long "width" |> Arg.defaultValue "40" |> Arg.typed Value.int
    Command.create "report"
    |> Command.about "Print a table, drawn with Flap.Console"
    |> Command.argKey width
    |> Command.handler (fun ctx ->
        let table =
            Flap.Console.Table.empty
            |> Flap.Console.Table.column "Item"
            |> Flap.Console.Table.column "Qty"
            |> Flap.Console.Table.row [ "apple"; "3" ]
            |> Flap.Console.Table.row [ "pear"; "12" ]
        ctx.Out(Flap.Console.Table.render table (Context.get width ctx) + "\n")
        0)

let fail =
    Command.create "fail"
    |> Command.about "Fail with an error and an exit code"
    |> Command.handlerResult (fun _ ->
        Error(HandlerError.fail "the disk is full" |> HandlerError.withTip "free some space" |> HandlerError.withCode 74))

let verbose =
    Arg.create "verbose" |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag |> Arg.global' |> Arg.help "Log what is happening to stderr"

let root =
    Command.create "handlers"
    |> Command.version "0.1.0"
    |> Command.about "Handlers, async and Ctrl+C"
    // `handlers --name Ada` is `handlers hello --name Ada`.
    |> Command.defaultSubcommand "hello"
    |> Command.arg verbose
    // Middleware on the root wraps every subcommand's handler: here it times the command (sync or async).
    |> Command.middleware (fun ctx next ->
        let clock = System.Diagnostics.Stopwatch.StartNew()
        let code = next ctx
        if Context.flag "verbose" ctx then
            ctx.Err("took " + string clock.ElapsedMilliseconds + " ms, exit code " + string code + "\n")
        code)
    // A hook before every handler: a place to set up logging from -v.
    |> Command.before (fun ctx ->
        if Context.flag "verbose" ctx then ctx.Err("running " + String.concat " " ctx.Path + "\n")
        Ok())
    |> Command.subcommand hello
    |> Command.subcommand wait
    |> Command.subcommand report
    |> Command.subcommand fail

[<EntryPoint>]
let main argv = Command.run (List.ofArray argv) root
