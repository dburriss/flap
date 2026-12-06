[<AutoOpen>]
module Flap.Tests.HelpText

open Flap
open Flap.Console

/// Matches a help request and gives its text, drawn plain with the built-in layout (what `ParseError.render`
/// gives). Help is data in the error; tests that look at colour or a custom renderer draw it themselves.
/// The usage of an error, drawn plain: `Usage: app [OPTIONS]`.
let usageText (u: ErrorUsage) : string = Help.renderUsage Messages.english Theme.plain u.Width u.Usage

/// An `ErrorUsage` whose usage line is `Usage: <command>` (no pieces after the name).
let errorUsageOf (command: string) : ErrorUsage = { Usage = { Command = command; Parts = [] }; Width = None }

let (|DisplayHelpText|_|) (e: ParseError) : string option =
    match e with
    | DisplayHelp _ -> Some(ParseError.render e)
    | _ -> None
