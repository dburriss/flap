namespace Prompts.Cli

open System.Collections.Generic
open Flap.Console
open Prompts.Domain

/// Builds the `Ask` and `Report` ports on top of `Flap.Console`. The only place that knows about both the
/// domain's questions and the console. Prompts, spinners and bars are drawn on stderr, so stdout stays data.
module ConsolePorts =

    let private stop (e: PromptError) : Stop =
        match e with
        | PromptError.Cancelled -> Cancelled
        | PromptError.EndOfInput -> Unavailable "the input ended before the question was answered"
        | PromptError.NotInteractive message -> Unavailable message
        | PromptError.EditorFailed message -> Unavailable message

    let private result (r: Result<'a, PromptError>) : Result<'a, Stop> = r |> Result.mapError stop

    /// Prompts through `env`: with no terminal (or CI) a prompt takes its default, and a secret says it cannot.
    let ask (env: PromptEnv) : Ask =
        { Text =
            fun q ->
                let cfg = Ask.Text.config q.Label
                let cfg = match q.Default with Some d -> Ask.Text.withDefault d cfg | None -> cfg
                Ask.text env (cfg |> Ask.Text.withParser q.Validate) |> result
          Secret =
            fun q ->
                let cfg = Ask.Password.config q.Label |> Ask.Password.withValidation q.Validate
                let cfg = if q.Confirm then Ask.Password.withConfirm cfg else cfg
                Ask.password env cfg |> result
          Confirm = fun label dflt -> Ask.confirm env (Ask.Confirm.config label dflt) |> result
          Toggle =
            fun q ->
                let cfg = Ask.Toggle.config q.Label q.Default |> Ask.Toggle.withLabels q.Yes q.No
                Ask.toggle env cfg |> result
          Choose =
            fun q ->
                let cfg = Ask.Select.config q.Label id q.Options
                let cfg = match List.tryFindIndex ((=) q.Default) q.Options with Some i -> Ask.Select.withDefault i cfg | None -> cfg
                // a long list is filterable: type to narrow it
                let cfg = if q.Options.Length > 7 then cfg |> Ask.Select.withFilter else cfg
                Ask.select env cfg |> result
          ChooseMany =
            fun q ->
                Ask.multiSelect env (Ask.MultiSelect.config q.Label id q.Options |> Ask.MultiSelect.withSelected (fun o -> List.contains o q.Selected))
                |> result }

    /// A spinner per `Start`, a bar per label for `Progress`, `System.Threading.Thread.Sleep` for `Wait`.
    /// `close` ends a spinner that is still open, for the `finally` in main.
    let report (term: Terminal) : Report * (unit -> unit) =
        let active: Driver.Handle option ref = ref None
        let bars = Dictionary<string, float -> unit>()

        let r =
            { Start = fun label -> active.Value <- Some(Driver.start term Spinner.dots label)
              Succeed =
                fun message ->
                    match active.Value with
                    | Some h ->
                        Driver.succeed h message
                        active.Value <- None
                    | None -> ()
              Progress =
                fun label fraction ->
                    if not (bars.ContainsKey label) then
                        bars[label] <- Driver.progress term (Progress.bar |> Progress.withLabel label)

                    bars[label] fraction
              Wait = fun ms -> System.Threading.Thread.Sleep ms }

        let close () =
            match active.Value with
            | Some h ->
                Driver.fail h "interrupted"
                active.Value <- None
            | None -> ()

        r, close
