namespace Flap

/// Everything outside the command line that a parse reads, as plain data, so the pure parsing functions
/// (`Command.tryParseIn` and friends) have one input instead of a variant per concern. Start from
/// `ParseInput.defaults` and set what you need:
/// `ParseInput.defaults |> ParseInput.withEnv env |> ParseInput.withConfig config`.
/// It carries nothing about terminals or colour: those only matter when an error is drawn.
type ParseInput =
    { /// Resolves environment variables (`Arg.env`, `Command.envPrefix`). The edge functions
      /// (`Command.parseIn`, `runIn`) use `RunIo.Env` instead.
      Env: string -> string option
      /// Config values layered under the command line and the environment and over the defaults.
      Config: Config
      /// Expands `@file` words (`Command.responseFiles`) by reading each file (`None`: it cannot be read).
      /// `None` leaves `@file` words as they are.
      ReadFile: (string -> string option) option
      /// Config files that could not be read, already rendered. They are reported as an error unless help or
      /// version was asked for.
      ConfigProblems: string list }

[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module ParseInput =
    /// No environment variables, no config, no response files, no problems.
    let defaults: ParseInput =
        { Env = (fun _ -> None)
          Config = Config.empty
          ReadFile = None
          ConfigProblems = [] }

    /// Resolve environment variables with `env`.
    let withEnv (env: string -> string option) (i: ParseInput) : ParseInput = { i with Env = env }

    /// Layer `config` under the command line and the environment (see `Config.ofList`, `ConfigFiles`).
    let withConfig (config: Config) (i: ParseInput) : ParseInput = { i with Config = config }

    /// Expand `@file` words with `read` (see `Command.responseFiles`).
    let withResponseFiles (read: string -> string option) (i: ParseInput) : ParseInput = { i with ReadFile = Some read }

    /// Report these (rendered) config file problems as an error, unless help or version was asked for.
    let withConfigProblems (problems: string list) (i: ParseInput) : ParseInput = { i with ConfigProblems = problems }
