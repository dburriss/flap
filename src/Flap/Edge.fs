namespace Flap

open System
open System.Threading.Tasks

/// The edge of the process: the real environment, terminals, console, files and `argv[0]`. Everything here is
/// .NET only (the public functions are not available under Fable), apart from `expandEdge`.
module internal Edge =

    open AppErrors

    let expandEdge (read: string -> string option) (io: RunIo) (argv: string list) (app: App) : Result<string list, string> =
        if app.Options.ResponseFiles.IsNone || (Complete.respond io.Env argv app).IsSome then
            Ok argv
        else
            match AppParse.expandResponseFiles read argv app with
            | Ok a -> Ok a
            | Error e ->
                let text = renderErrorWith io.Env io.OutTty io.ErrTty app e
                Error(if text.EndsWith "\n" then text else text + "\n")

#if !FABLE_COMPILER
    // The real files for response files: `None` when a file is missing or cannot be read.
    let private readFile (path: string) : string option =
        try
            if System.IO.File.Exists path then Some(System.IO.File.ReadAllText path) else None
        with _ ->
            None

    // The process's environment and terminals; help is wrapped to the terminal when stdout is one.
    // The program name the process was started as (`argv[0]`), for `App.multicall`.
    let private argv0 () : string =
        match System.Environment.GetCommandLineArgs() with
        | [||] -> ""
        | a -> a.[0]

    let internal edge (app: App) =
        let app = AppParse.forProgram (argv0 ()) app
        let env (name: string) : string option =
            match System.Environment.GetEnvironmentVariable name with
            | null -> None
            | v -> Some v
        let outTty = Flap.Console.Terminal.isOutputTty ()
        let app =
            match app.Look.HelpWidth with
            | None when outTty -> { app with Look = { app.Look with HelpWidth = Some(min 100 ((Flap.Console.Terminal.system ()).Width())) } }
            | _ -> app
        env, outTty, Flap.Console.Terminal.isErrorTty (), app

    // The process's I/O for `run`: Ctrl+C is `Console.CancelKeyPress` (cancelled, so the process is not killed).
    let internal processIo (env: string -> string option) (outTty: bool) (errTty: bool) : RunIo =
        { Env = env
          Out = fun s -> System.Console.Out.Write s
          Err = fun s -> System.Console.Error.Write s
          OutTty = outTty
          ErrTty = errTty
          OnInterrupt =
            fun f ->
                let h = ConsoleCancelEventHandler(fun _ e ->
                    e.Cancel <- true
                    f ())
                System.Console.CancelKeyPress.AddHandler h
                fun () -> System.Console.CancelKeyPress.RemoveHandler h
          Exit = fun code -> exit code }

    // The input of the real process: `@file` words are real files.
    let private processInput : ParseInput = ParseInput.defaults |> ParseInput.withResponseFiles readFile

    let parseWithConfigFiles (search: ConfigSearch) (argv: string list) (app: App) : Matches =
        let env, outTty, errTty, app = edge app
        let config, problems = ConfigSearch.load (AppParse.explicitConfigPath env search.ExplicitArg argv app) search
        let input =
            processInput
            |> ParseInput.withConfig config
            |> ParseInput.withConfigProblems (problems |> List.map ConfigError.render)
        match AppParse.parseIn (processIo env outTty errTty) input argv app with
        | Ok m -> m
        | Error code -> exit code

    let parse (argv: string list) (app: App) : Matches =
        let env, outTty, errTty, app = edge app
        match AppParse.parseIn (processIo env outTty errTty) processInput argv app with
        | Ok m -> m
        | Error code -> exit code

    let run (argv: string list) (app: App) : int =
        let env, outTty, errTty, app = edge app
        Dispatch.runIn (processIo env outTty errTty) processInput argv app

    let runTask (argv: string list) (app: App) : Task<int> =
        let env, outTty, errTty, app = edge app
        Dispatch.runTaskIn (processIo env outTty errTty) processInput argv app

    let runAsync (argv: string list) (app: App) : Async<int> =
        async { return! runTask argv app |> Async.AwaitTask }
#endif
