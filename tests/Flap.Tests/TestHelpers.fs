[<AutoOpen>]
module Flap.Tests.TestHelpers

open Flap
open Flap.Console

/// Matches a help request and gives its text, drawn plain with the built-in layout (what `ParseError.render`
/// gives). Help is data in the error; tests that look at colour or a custom renderer draw it themselves.
/// The usage of an error, drawn plain: `Usage: app [OPTIONS]`.
let usageText (u: ErrorUsage) : string = Help.renderUsage Messages.english Theme.plain None u.Usage

/// An `ErrorUsage` whose usage line is `Usage: <command>` (no pieces after the name).
let errorUsageOf (command: string) : ErrorUsage = { Usage = { Command = command; Parts = [] } }

/// A parse error drawn as the app would draw it on a plain stream: its width, colour choice and help renderer apply.
let renderHelpFor (app: App) (e: ParseError) : string = App.renderErrorWith (fun _ -> None) false false app e

let (|DisplayHelpText|_|) (e: ParseError) : string option =
    match e with
    | DisplayHelp _ -> Some(ParseError.render e)
    | _ -> None

/// What an in-memory run of the edge (`Command.parseIn`) produced: `Ok matches`, or `Error code` when something was
/// printed and the program would end with `code`; and what went to stdout and stderr.
type EdgeRun =
    { Result: Result<Matches, int>
      Out: string
      Err: string }

/// A `RunIo` that writes to the two builders, with the given environment and terminals. Nothing exits.
let edgeIo (env: string -> string option) (outTty: bool) (errTty: bool) (out: System.Text.StringBuilder) (err: System.Text.StringBuilder) : RunIo =
    { Env = env
      Out = fun s -> out.Append s |> ignore
      Err = fun s -> err.Append s |> ignore
      OutTty = outTty
      ErrTty = errTty
      OnInterrupt = fun _ -> (fun () -> ())
      Exit = ignore }

/// Run `Command.parseIn` in memory and capture its output.
let parseEdge (env: string -> string option) (outTty: bool) (errTty: bool) (input: ParseInput) (argv: string list) (app: App) : EdgeRun =
    let out, err = System.Text.StringBuilder(), System.Text.StringBuilder()
    let r = App.parseIn (edgeIo env outTty errTty out err) input argv app
    { Result = r; Out = out.ToString(); Err = err.ToString() }

/// The input of a pure parse with this environment and config.
let inputOf (env: string -> string option) (config: Config) : ParseInput =
    ParseInput.defaults |> ParseInput.withEnv env |> ParseInput.withConfig config
