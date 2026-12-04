open Flap
open Flap.Console

// "Pass --name or answer the prompt": every value below comes from the command line when it is given and
// from a prompt on stderr when it is not. stdout carries only the result, so `prompts | cat` stays clean.

let port = Arg.create "port" |> Arg.long "port" |> Arg.help "Port (asked when missing)" |> Arg.typed Value.int

let command =
    Command.create "prompts"
    |> Command.version "0.1.0"
    |> Command.about "Flap.Console prompts (Native AOT)"
    |> Command.arg (Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.help "Your name (asked when missing)")
    |> Command.argKey port
    |> Command.arg (Arg.create "yes" |> Arg.short 'y' |> Arg.long "yes" |> Arg.flag |> Arg.help "Do not ask for confirmation")
    |> Command.arg (Arg.create "no-input" |> Arg.long "no-input" |> Arg.flag |> Arg.help "Never ask: use defaults, fail where there is none")

let private ( >>= ) r f = Result.bind f r

let ask (m: Matches) : Result<string * int * bool, PromptError> =
    // The policy is explicit: with --no-input a missing value is an error instead of a prompt or a default.
    let env =
        Ask.system ()
        |> Ask.withNonInteractive (if Matches.flag "no-input" m then NonInteractive.Fail else NonInteractive.UseDefault)

    Ask.ifMissing (Matches.tryString "name" m) (fun () -> Ask.text env (Ask.Text.config "Name" |> Ask.Text.withDefault "world"))
    >>= fun name ->
        Ask.ifMissing (Matches.tryGet port m) (fun () ->
            Ask.text env (Ask.Text.config "Port" |> Ask.Text.withDefault "8080" |> Ask.Text.withParser Value.int))
        >>= fun port ->
            Ask.ifMissing (if Matches.flag "yes" m then Some true else None) (fun () ->
                Ask.confirm env (Ask.Confirm.config $"Serve {name} on port {port}?" true))
            |> Result.map (fun go -> name, port, go)

[<EntryPoint>]
let main argv =
    let m = command |> Command.parse (List.ofArray argv)

    match ask m with
    | Ok(name, port, true) ->
        System.Console.WriteLine $"serving {name} on port {port}"
        0
    | Ok(_, _, false) ->
        System.Console.Error.WriteLine "not serving"
        1
    | Error PromptError.Cancelled -> 130
    | Error e ->
        Terminal.println (Terminal.stderr ()) (Style.empty |> Style.fg Red) ("error: " + Ask.describe e)
        1
