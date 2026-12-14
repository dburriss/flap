// A quick look at the Flap.Console prompts and a spinner: text, password, yes/no, the Yes/No toggle,
// select, multi-select, then a spinner. Build Flap.Console first, then from the repository root:
//   dotnet build src/Flap.Console -c Debug -f net10.0 && dotnet fsi samples/console-prompts.fsx
// Escape or Ctrl+C at any prompt stops the script. Prompts and the spinner draw on stderr.
#r "../src/Flap.Console/bin/Debug/net10.0/Flap.Console.dll"

open System
open System.Threading
open Flap.Console

let env = Ask.system ()
let term = Terminal.stderr ()

// The answer, or a message and exit when the prompt was cancelled or could not ask.
let answer (r: Result<'a, PromptError>) : 'a =
    match r with
    | Ok v -> v
    | Error e ->
        eprintfn "%s" (Ask.describe e)
        exit 1

let name = Ask.text env (Ask.Text.config "Name" |> Ask.Text.withDefault "world") |> answer
let _secret = Ask.password env (Ask.Password.config "Token" |> Ask.Password.withConfirm) |> answer
let carryOn = Ask.confirm env (Ask.Confirm.config "Carry on?" true) |> answer

let overwrite =
    Ask.toggle env (Ask.Toggle.config "Overwrite it?" false) |> answer

let delete =
    Ask.toggle env (Ask.Toggle.config "Delete the account?" false |> Ask.Toggle.withLabels "Delete" "Keep")
    |> answer

let region = Ask.select env (Ask.Select.config "Region" id [ "eu-west-1"; "us-east-1"; "ap-south-1" ]) |> answer

let features =
    Ask.multiSelect env (Ask.MultiSelect.config "Features" id [ "auth"; "logs"; "metrics" ]) |> answer

// A spinner at the end, while some "work" happens.
Driver.run term Spinner.dots $"Setting up {name} in {region}" (fun () -> Thread.Sleep 2500)

eprintfn "carry on: %b, overwrite: %b, delete: %b, features: %s" carryOn overwrite delete (String.concat ", " features)
