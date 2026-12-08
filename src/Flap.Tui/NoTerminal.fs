namespace Flap.Tui

/// What the process is attached to, as the facts a program needs to decide whether it can run: build it from
/// the real process (`Console.IsInputRedirected`, `Console.IsOutputRedirected`, `CI`, `TERM`) at the edge, or
/// write it by hand in a test.
type Environment =
    {
        /// Whether stdin is a terminal (not a pipe or a file).
        StdinIsTerminal: bool
        /// Whether the stream the program draws on is a terminal.
        OutputIsTerminal: bool
        /// Whether this is a CI run (the `CI` environment variable is set).
        Ci: bool
        /// The value of `TERM`, if it is set.
        Term: string option
    }

/// What a program does when there is no terminal to run on. The default is `Fail`: a UI that quietly turned into
/// a report when piped would surprise people, so a fallback is something the author opts into.
[<RequireQualifiedAccess>]
type NoTerminal =
    /// Fail with a message that says an interactive terminal is needed.
    | Fail
    /// Render the view once at this size and print it.
    | StaticView of Size
    /// Hand over to the author's own handler (the decision is `Launch.UseCustom`; running it is up to the caller).
    | Custom

/// What to do, decided from the environment and the program's `NoTerminal` setting.
[<RequireQualifiedAccess>]
type Launch =
    /// There is a terminal: run the loop.
    | Run
    /// Do not run; fail with this message.
    | Fail of message: string
    /// Do not run the loop; render the view once at this size and print it.
    | UseStaticView of Size
    /// Do not run the loop; the author's own handler takes over.
    | UseCustom

[<RequireQualifiedAccess>]
module NoTerminal =

    /// Why there is no terminal, one reason per problem: stdin or the output is not a terminal, `CI` is set, or
    /// `TERM` is `dumb`. Empty when there is a terminal. An unset `TERM` is not a reason.
    let reasons (env: Environment) : string list =
        [ if not env.StdinIsTerminal then "stdin is not a terminal"
          if not env.OutputIsTerminal then "the output is not a terminal"
          if env.Ci then "this is a CI run (CI is set)"
          match env.Term with
          | Some t when t.Trim().ToLowerInvariant() = "dumb" -> "TERM is dumb"
          | _ -> () ]

    /// Run when there is a terminal; otherwise do what `fallback` says. `Fail` carries the message
    /// `An interactive terminal is needed (<reasons>).`
    let decide (env: Environment) (fallback: NoTerminal) : Launch =
        match reasons env with
        | [] -> Launch.Run
        | why ->
            match fallback with
            | NoTerminal.Fail -> Launch.Fail("An interactive terminal is needed (" + String.concat "; " why + ").")
            | NoTerminal.StaticView size -> Launch.UseStaticView size
            | NoTerminal.Custom -> Launch.UseCustom
