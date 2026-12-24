/// The exit codes of `flap`, the part of the script contract a shell branches on. Every handler takes its codes
/// from here.
module Flap.Cli.ExitCode

open Flap
open Flap.Console

/// It worked (and `flap confirm` was answered yes).
let ok = 0

/// It failed (and `flap confirm` was answered no).
let failure = 1

/// The command line was wrong. Flap's own parser exits with it; listed so scripts and docs have every code here.
let usage = 2

/// A prompt had nobody to ask (no terminal, `CI`, `--non-interactive`) and no default to take.
let noTerminal = 3

/// Cancelled: Ctrl+C, or Escape in a prompt.
let cancelled = 130

/// The exit code for a prompt that gave no answer.
let ofPromptError (error: PromptError) : int =
    match error with
    | PromptError.Cancelled -> cancelled
    | PromptError.NotInteractive _ -> noTerminal
    | PromptError.EndOfInput
    | PromptError.EditorFailed _ -> failure

/// A prompt that gave no answer, as the handler's error: `error: <why>` on stderr and `ofPromptError`'s code.
let promptFailure (error: PromptError) : HandlerError =
    HandlerError.fail (Ask.describe error) |> HandlerError.withCode (ofPromptError error)
