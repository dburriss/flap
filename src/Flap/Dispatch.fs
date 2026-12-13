namespace Flap

open System
open System.Threading
open System.Threading.Tasks

/// Handler dispatch: finding the handler of the deepest matched command and running it inside its middleware,
/// as a sync pipeline or a Task pipeline. Output goes to the `RunIo` it is given.
module internal Dispatch =

    open AppErrors

    // Follow `Sub` down the definition: the deepest command matched, the matches on the way (deepest first) and,
    // when the name is not a declared subcommand, the external subcommand taken by `allowExternalSubcommands`.
    let resolve (root: Command) (m: Matches) : Invocation =
        let rec walk (cmd: Command) (m: Matches) (chain: Matches list) (path: string list) (wraps: Middleware list) =
            match m.Sub with
            | None -> cmd, m, chain, path, None, wraps @ cmd.Middleware
            | Some(name, sm) ->
                let persistent = wraps @ (cmd.Middleware |> List.filter (fun w -> w.Persistent))
                match cmd.Subcommands |> List.tryFind (fun s -> List.contains name (Help.commandNames s)) with
                | Some sub when sub.Passthrough ->
                    // The words after a passthrough's name are the external args; its own handler still runs.
                    let sub = Help.inheritFrom cmd sub
                    sub, sm, sm :: chain, path @ [ sub.Name ], Some(sub.Name, Matches.externalArgs sm), persistent @ sub.Middleware
                | Some sub -> walk (Help.inheritFrom cmd sub) sm (sm :: chain) (path @ [ sub.Name ]) persistent
                | None -> cmd, m, chain, path, Some(name, Matches.externalArgs sm), wraps @ cmd.Middleware
        let cmd, leaf, chain, path, ext, wraps = walk root m [ m ] [] []
        let ctx: Context =
            { Leaf = leaf
              Chain = chain
              Path = path
              Command = cmd
              External = ext
              Cancel = CancellationToken.None
              Out = ignore
              Err = ignore
              Theme = Flap.Console.Theme.plain
              Look = { Level = Flap.Console.NoColour; Theme = Flap.Console.Theme.plain; Glyphs = Flap.Console.GlyphSet.Unicode }
              PluginHost = None }
        { Context = ctx; Handler = cmd.Handler; Middleware = wraps }

    // What the run writes to stderr is drawn with: the error theme at the stream's colour level, and the messages.
    type private Rendering = { LookTheme: Flap.Console.Theme; LookMessages: Messages }

    let private handlerErrorText (look: Rendering) (e: HandlerError) : string =
        let theme = look.LookTheme
        let err =
            Flap.Console.Style.render
                (if theme.Failure = Flap.Console.Style.empty then Flap.Console.Style.empty else Flap.Console.Style.bold theme.Failure)
                look.LookMessages.LabelError
        let tip = Flap.Console.Style.render theme.Tip look.LookMessages.LabelTip
        err + " " + e.Message + (match e.Tip with Some t -> "\n\n  " + tip + " " + t | None -> "") + "\n"

    // Parse and pick the handler. `Error code`: help, version, a parse error or a completion request was printed
    // and the run is over.
    let private prepare (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : Result<Context * Handler option * Middleware list * Rendering, int> =
        let app = withThemeFlag argv app
        match AppParse.parseInPeeled io input argv app with
        | Error code -> Error code
        | Ok m ->
            let inv = resolve app.Command m
            let colours = coloursFor io.Env io.OutTty io.ErrTty app
            let ctx =
                { inv.Context with
                    Out = io.Out
                    Err = io.Err
                    Theme = colours.OutTheme
                    Look = lookFor io.Env io.OutTty app
                    PluginHost = pluginHostOf io.Env app }
            Ok(ctx, inv.Handler, inv.Middleware, { LookTheme = colours.ErrTheme; LookMessages = messagesOf app })

    let private definitionError (io: RunIo) (theme: Rendering) (message: string) : int =
        io.Err(ParseError.renderMessages theme.LookMessages theme.LookTheme (DefinitionError message) + "\n")
        ParseError.exitCode (DefinitionError message)

    // The commands without a handler: a group shows its help, anything else is a definition error.
    let private noHandler (io: RunIo) (theme: Rendering) (app: App) (ctx: Context) : int =
        let name = String.concat " " (programOf io.Env app :: ctx.Path)
        match ctx.External with
        | Some(ext, _) -> definitionError io theme ("no handler for external subcommand '" + ext + "' of '" + name + "'")
        | None when ctx.Command.Subcommands.IsEmpty -> definitionError io theme ("no handler for '" + name + "'")
        | None ->
            // A group without a handler of its own shows its help, like `app group --help`.
            match AppParse.tryParseInPeeled (ParseInput.defaults |> ParseInput.withEnv io.Env) (ctx.Path @ [ "--help" ]) app with
            | Error(DisplayHelp _ as help) ->
                let text = renderErrorWith io.Env io.OutTty io.ErrTty app help
                io.Out(if text.EndsWith "\n" then text else text + "\n")
                0
            | _ -> definitionError io theme ("no handler for '" + name + "'")

    let private finish (io: RunIo) (theme: Rendering) (r: Result<int, HandlerError>) : int =
        match r with
        | Ok code -> code
        | Error e ->
            io.Err(handlerErrorText theme e)
            e.Code

    let private fromException (io: RunIo) (theme: Rendering) (ex: exn) : int =
        io.Err(handlerErrorText theme (HandlerError.fail ex.Message))
        1

    // The conventional exit code of a process that ended on SIGINT.
    [<Literal>]
    let private InterruptedCode = 130

    // Whether the handler and everything around it return exit codes directly (no Task anywhere).
    let private isSyncPipeline (handler: Handler) (wraps: Middleware list) : bool =
        (match handler with
         | SyncHandler _ -> true
         | TaskHandler _ -> false)
        && wraps |> List.forall (fun w ->
            match w.Kind with
            | TaskMiddleware _ -> false
            | _ -> true)

    // The handler wrapped in its middleware, outermost first, as one function. A hook's `Error` is printed here,
    // where the theme and the writers are known.
    let private syncPipeline
        (io: RunIo)
        (theme: Rendering)
        (h: Context -> Result<int, HandlerError>)
        (wraps: Middleware list)
        : Context -> int =
        let inner (ctx: Context) = finish io theme (h ctx)
        let wrap (w: Middleware) (next: Context -> int) : Context -> int =
            match w.Kind with
            | SyncMiddleware f -> fun ctx -> f ctx next
            | Hooks(b, a) ->
                fun ctx ->
                    match (match b with Some b -> b ctx | None -> Ok()) with
                    | Error e -> finish io theme (Error e)
                    | Ok() ->
                        let code = next ctx
                        match a with
                        | Some a -> a ctx code
                        | None -> code
            | TaskMiddleware _ -> failwith "a Task middleware needs the Task pipeline"
        List.foldBack wrap wraps inner

    let private taskPipeline
        (io: RunIo)
        (theme: Rendering)
        (h: Handler)
        (wraps: Middleware list)
        : Context -> Task<int> =
        let inner (ctx: Context) : Task<int> =
            match h with
            | SyncHandler f -> Task.FromResult(finish io theme (f ctx))
            | TaskHandler f ->
                task {
                    let! r = f ctx
                    return finish io theme r
                }
        let wrap (w: Middleware) (next: Context -> Task<int>) : Context -> Task<int> =
            match w.Kind with
            | TaskMiddleware f -> fun ctx -> f ctx next
            | Hooks(b, a) ->
                fun ctx ->
                    task {
                        match (match b with Some b -> b ctx | None -> Ok()) with
                        | Error e -> return finish io theme (Error e)
                        | Ok() ->
                            let! code = next ctx
                            match a with
                            | Some a -> return a ctx code
                            | None -> return code
                    }
            | SyncMiddleware f ->
                fun ctx ->
                    task {
                        if Blocking.canBlock then
                            return f ctx (fun c -> Blocking.await (next c))
                        else
                            return failwith "a sync middleware cannot wrap a Task or Async handler under Fable: use middlewareTask, middlewareAsync, before or after"
                    }
        List.foldBack wrap wraps inner

    // Run a task pipeline. Ctrl+C: the first press cancels `ctx.Cancel`, the second leaves at once (code 130). A
    // task that ends cancelled is code 130 and prints nothing. The source is not disposed: it has no timer or wait
    // handle, so there is nothing to release (and it keeps this Fable-compatible).
    let private execTask (io: RunIo) (theme: Rendering) (ctx: Context) (run: Context -> Task<int>) : Task<int> =
        task {
            let cts = new CancellationTokenSource()
            let presses = ref 0
            let unsubscribe =
                io.OnInterrupt(fun () ->
                    presses.Value <- presses.Value + 1
                    if presses.Value = 1 then cts.Cancel() else io.Exit InterruptedCode)
            try
                try
                    return! run { ctx with Cancel = cts.Token }
                with
                | :? OperationCanceledException -> return InterruptedCode
                | ex -> return fromException io theme ex
            finally
                unsubscribe ()
        }

    // The contract a host gave on the command line (`--flap-contract`) comes off the words, and the run's
    // environment answers for it, before anything reads either.
    let private peeled (io: RunIo) (argv: string list) : RunIo * string list =
        let words, env = PluginHost.peel argv io.Env
        { io with Env = env }, words

    let runTaskIn (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : Task<int> =
        let io, argv = peeled io argv
        match prepare io input argv app with
        | Error code -> Task.FromResult code
        | Ok(ctx, handler, wraps, theme) ->
            match handler with
            | None -> Task.FromResult(noHandler io theme app ctx)
            | Some(SyncHandler f as h) when isSyncPipeline h wraps ->
                Task.FromResult(
                    try
                        syncPipeline io theme f wraps ctx
                    with ex ->
                        fromException io theme ex
                )
            | Some h -> execTask io theme ctx (taskPipeline io theme h wraps)

    let runIn (io: RunIo) (input: ParseInput) (argv: string list) (app: App) : int =
        let io, argv = peeled io argv
        match prepare io input argv app with
        | Error code -> code
        | Ok(ctx, handler, wraps, theme) ->
            match handler with
            | None -> noHandler io theme app ctx
            | Some(SyncHandler f as h) when isSyncPipeline h wraps ->
                try
                    syncPipeline io theme f wraps ctx
                with ex ->
                    fromException io theme ex
            | Some h ->
                if Blocking.canBlock then
                    Blocking.await (execTask io theme ctx (taskPipeline io theme h wraps))
                else
                    definitionError io theme ("'" + String.concat " " (programOf io.Env app :: ctx.Path) + "' has a Task or Async handler or middleware: use Command.runTaskWith or runAsyncWith")
