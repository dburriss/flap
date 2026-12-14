namespace Demo.Cli

open Flap
open Flap.Console
open Demo.Domain

/// Everything the commands need from the outside world, built once in `main` (`DemoSystem.deps`) and replaced by
/// fakes in the tests.
type Deps =
    { Settings: SettingsStore
      Documents: Documents
      /// Files, processes and the environment of plugin management.
      PluginEnv: PluginEnv
      /// Where `plugin install` (and `setup`) can install from.
      Installers: Installer list
      /// Where questions are asked (stderr and stdin).
      Prompt: PromptEnv
      /// Where spinners and progress bars are drawn (stderr).
      Status: Terminal }

/// The name of the program, and of its plugins' prefix (`flap-demo-tui`).
module Host =

    [<Literal>]
    let Name = "flap-demo"

    [<Literal>]
    let Version = DefaultPlugins.Version

    /// The variable that overrides the saved theme for one run.
    [<Literal>]
    let ThemeVariable = "FLAP_DEMO_THEME"

/// Console output shared by the slices. Exit codes: 0 ok, 1 a failure, 2 a usage problem the domain found.
module Output =

    let explain (e: DomainError) : string =
        match e with
        | UnknownTheme(name, _) -> "there is no theme '" + name + "'"
        | UnknownFormat source -> "cannot tell the format of '" + source + "' from its extension"
        | Unreadable(source, reason) -> "cannot read " + source + ": " + reason
        | SaveFailed reason -> "cannot save the settings: " + reason

    let private tipFor (e: DomainError) : string option =
        match e with
        | UnknownTheme(_, known) -> Some("the themes are " + String.concat ", " known)
        | UnknownFormat _ -> Some "say which with --format json, --format yaml or --format markdown"
        | _ -> None

    let private codeOf (e: DomainError) : int =
        match e with
        | UnknownTheme _
        | UnknownFormat _ -> 2
        | Unreadable _
        | SaveFailed _ -> 1

    let error (e: DomainError) : HandlerError =
        let err = HandlerError.fail (explain e) |> HandlerError.withCode (codeOf e)
        match tipFor e with
        | Some tip -> err |> HandlerError.withTip tip
        | None -> err

    /// Print a use case result through the context, or turn its error into a Flap `HandlerError`.
    let report (ctx: Context) (render: 'a -> string) (result: Result<'a, DomainError>) : Result<int, HandlerError> =
        match result with
        | Ok a ->
            ctx.Out(render a + "\n")
            Ok 0
        | Error e -> Error(error e)

    /// A prompt that did not answer, as a handler error: Ctrl+C is 130, no terminal is a usage problem.
    let promptError (tip: string) (e: PromptError) : HandlerError =
        match e with
        | PromptError.Cancelled
        | PromptError.EndOfInput -> HandlerError.fail "cancelled" |> HandlerError.withCode 130
        | PromptError.NotInteractive reason -> HandlerError.fail reason |> HandlerError.withTip tip |> HandlerError.withCode 2
        | PromptError.EditorFailed reason -> HandlerError.fail reason
