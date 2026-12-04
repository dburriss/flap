open Flap
open Flap.Console

// "Pass --name or answer the prompt": every value below comes from the command line when it is given and
// from a prompt on stderr when it is not. stdout carries only the result, so `prompts | cat` stays clean.

let port = Arg.create "port" |> Arg.long "port" |> Arg.help "Port (asked when missing)" |> Arg.typed Value.int

let regions = [ "eu-west-1"; "eu-central-1"; "us-east-1"; "us-west-2"; "ap-southeast-2" ]
let features = [ "auth"; "cache"; "logs"; "metrics" ]

let command =
    Command.create "prompts"
    |> Command.version "0.1.0"
    |> Command.about "Flap.Console prompts (Native AOT)"
    |> Command.arg (Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.help "Your name (asked when missing)")
    |> Command.argKey port
    |> Command.arg (Arg.create "region" |> Arg.long "region" |> Arg.possibleValues regions |> Arg.help "Region (asked when missing)")
    |> Command.arg (Arg.create "feature" |> Arg.long "feature" |> Arg.append |> Arg.possibleValues features |> Arg.help "Feature to enable, repeatable (asked when none is given)")
    |> Command.arg (Arg.create "yes" |> Arg.short 'y' |> Arg.long "yes" |> Arg.flag |> Arg.help "Do not ask for confirmation")
    |> Command.arg (Arg.create "no-input" |> Arg.long "no-input" |> Arg.flag |> Arg.help "Never ask: use defaults, fail where there is none")

let private ( >>= ) r f = Result.bind f r

type Plan =
    { Name: string
      Port: int
      Region: string
      Features: string list }

let ask (m: Matches) : Result<Plan * bool, PromptError> =
    // The policy is explicit: with --no-input a missing value is an error instead of a prompt or a default.
    let env =
        Ask.system ()
        |> Ask.withNonInteractive (if Matches.flag "no-input" m then NonInteractive.Fail else NonInteractive.UseDefault)

    Ask.ifMissing (Matches.tryString "name" m) (fun () -> Ask.text env (Ask.Text.config "Name" |> Ask.Text.withDefault "world"))
    >>= fun name ->
        Ask.ifMissing (Matches.tryGet port m) (fun () ->
            Ask.text env (Ask.Text.config "Port" |> Ask.Text.withDefault "8080" |> Ask.Text.withParser Value.int))
        >>= fun port ->
            // a long list with a filter: type "west" to narrow it
            Ask.ifMissing (Matches.tryString "region" m) (fun () ->
                Ask.select env (Ask.Select.config "Region" id regions |> Ask.Select.withFilter |> Ask.Select.withPageSize 4))
            >>= fun region ->
                // repeatable arg: given on the command line, or a multi-select
                Ask.ifMissing (match Matches.getMany "feature" m with [] -> None | fs -> Some fs) (fun () ->
                    Ask.multiSelect env (Ask.MultiSelect.config "Features" id features |> Ask.MultiSelect.withSelected (fun f -> f = "logs")))
                >>= fun chosen ->
                    let plan = { Name = name; Port = port; Region = region; Features = chosen }

                    Ask.ifMissing (if Matches.flag "yes" m then Some true else None) (fun () ->
                        Ask.confirm env (Ask.Confirm.config $"Serve {name} on port {port} in {region}?" true))
                    |> Result.map (fun go -> plan, go)

[<EntryPoint>]
let main argv =
    let m = command |> Command.parse (List.ofArray argv)

    match ask m with
    | Ok(_, false) ->
        System.Console.Error.WriteLine "not serving"
        1
    | Ok(p, true) ->
        let features = if p.Features.IsEmpty then "no features" else String.concat "," p.Features
        System.Console.WriteLine $"serving {p.Name} on port {p.Port} in {p.Region} with {features}"
        0
    | Error PromptError.Cancelled -> 130
    | Error e ->
        Terminal.println (Terminal.stderr ()) (Style.empty |> Style.fg Red) ("error: " + Ask.describe e)
        1
