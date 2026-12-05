namespace Flap

/// The text Flap itself writes: help headings and notes, `error:` and `tip:`, every `ParseError` message, the
/// parser's reasons and tips, deprecation warnings. A plain record of strings and functions (no format strings,
/// no resources), so a translation can reorder the pieces of a sentence and choose a plural from a count, and
/// it works under Native AOT and Fable. `Messages.english` is the default and reproduces Flap's output exactly;
/// set another with `Command.messages` on the root command (subcommands use it too). Pure: nothing here reads
/// the environment; see `Messages.fromLocale` for choosing one at the edge.
///
/// Arguments are already quoted-free names or values; the template adds any quotes. Not covered: the bodies of
/// `Command.check` messages (they are for the developer), the reasons of the built-in `Value` parsers and of
/// your own validators, the per-shell completion install instructions, the problems found while loading config files, and generated
/// man pages and Markdown.
type Messages =
    { // --- help layout ---
      /// `Usage` (the colon comes from `HeadingColon`, so a language can write `Utilisation :`).
      HeadingUsage: string
      HeadingArguments: string
      HeadingOptions: string
      HeadingCommands: string
      HeadingExamples: string
      /// The heading of the `--help` list of values that have descriptions.
      HeadingPossibleValues: string
      /// What follows every heading and the usage label: `:`.
      HeadingColon: string
      /// The heading of the default subcommand's options in the root's help; the argument is its name.
      HeadingDefaultCommand: string -> string
      /// The `OPTIONS` of `[OPTIONS]` in the usage line.
      PlaceholderOptions: string
      /// The `COMMAND` of `[COMMAND]` / `<COMMAND>` in the usage line.
      PlaceholderCommand: string
      // --- built-in flags and subcommand ---
      /// What `-h` says about itself.
      HelpShort: string
      /// What `--help` says about itself.
      HelpLong: string
      HelpVersion: string
      /// The `help` subcommand's description.
      HelpSubcommand: string
      // --- notes after an argument's text ---
      NoteDefault: string -> string
      NoteDefaultMissing: string -> string
      NoteEnv: string -> string
      NoteConfig: string -> string
      /// The argument is the value names, in order, comma-separated by the template; deprecated ones are already
      /// marked with `NoteDeprecatedValue`.
      NotePossibleValues: string list -> string
      NoteDeprecated: string
      NoteDeprecatedValue: string -> string
      /// Marks the default subcommand in the command list.
      NoteDefaultCommand: string
      // --- labels ---
      LabelError: string
      LabelTip: string
      LabelWarning: string
      // --- parse errors (after the label) ---
      ErrInvalidDefinition: string -> string
      /// The arguments missing, as a count (for plurals); the names follow on their own lines.
      ErrRequired: int -> string
      ErrUnexpectedArgument: string -> string
      ErrUnrecognizedSubcommand: string -> string
      ErrAmbiguousSubcommand: string -> string list -> string
      ErrAmbiguousArgument: string -> string list -> string
      /// Path, reason.
      ErrResponseFile: string -> string -> string
      ErrValueRequired: string -> string
      /// Argument, value, reason.
      ErrInvalidValue: string -> string -> string -> string
      /// Argument, value.
      ErrUnexpectedValue: string -> string -> string
      ErrMoreValues: string -> string
      ErrEqualsNeeded: string -> string
      /// Argument, the other argument.
      ErrConflict: string -> string -> string
      /// Argument, the argument it needs.
      ErrRequiresAlso: string -> string -> string
      /// Argument, reason (a `WhyRequired*` text).
      ErrRequiredIf: string -> string -> string
      ErrExclusive: string -> string
      ErrSubcommandRequired: string
      ErrGroupConflict: string -> string
      ErrGroupRequired: string -> string
      ErrUnknownConfigKey: string -> string -> string
      // --- tips (after the tip label) ---
      TipSimilarArgument: string -> string
      TipSimilarSubcommand: string -> string
      TipSimilarValue: string -> string
      TipSimilarKey: string -> string
      /// A short flag a positional could take as a value after `--`; the argument is the flag.
      TipPassAsValue: string -> string
      TipUse: string -> string
      // --- reasons the parser gives for a bad value ---
      /// Variable name, reason.
      WhyFromEnv: string -> string -> string
      /// Config origin, key, reason.
      WhyFromConfig: string -> string -> string -> string
      WhyDefault: string -> string
      WhyDefaultMissing: string -> string
      WhyExpectedBool: string
      WhyExpectedNumber: string
      WhyExpectedSingle: string
      WhyNotAccepted: string
      WhyExpectedOneOf: string list -> string
      /// The condition, from `WhyIs`.
      WhyRequiredWhen: string -> string
      /// The condition, from `WhyGiven`.
      WhyRequiredUnless: string -> string
      /// `(name, value)` pairs that all hold: `'--mode' is 'remote'`.
      WhyIs: (string * string) list -> string
      /// Names that are all given.
      WhyGiven: string list -> string
      WhyIncludesItself: string
      WhyTooDeep: int -> string
      WhyUnreadable: string
      // --- deprecation warnings ---
      /// Subject (from a `Subject*` text), the deprecation message ("" if none), the replacement.
      WarnDeprecated: string -> string -> string option -> string
      SubjectArgument: string -> string
      /// The alias used, the argument it belongs to.
      SubjectAlias: string -> string -> string
      SubjectSubcommand: string -> string
      /// The alias used, the subcommand path.
      SubjectSubcommandAlias: string -> string -> string
      /// The value, the argument.
      SubjectValue: string -> string -> string
      /// The argument, the environment variable.
      SubjectEnvArgument: string -> string -> string
      // --- the built-in `completion` subcommand ---
      CompletionShellHelp: string
      CompletionInstructionsHelp: string
      CompletionInstalling: string
      CompletionAbout: string }

[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Messages =
    let private quoted (xs: string list) = xs |> List.map (fun c -> "'" + c + "'") |> String.concat ", "

    /// Flap's own text, in English. Copy it to start a translation.
    let english : Messages =
        { HeadingUsage = "Usage"
          HeadingArguments = "Arguments"
          HeadingOptions = "Options"
          HeadingCommands = "Commands"
          HeadingExamples = "Examples"
          HeadingPossibleValues = "Possible values"
          HeadingColon = ":"
          HeadingDefaultCommand = fun name -> "Options of the default command '" + name + "'"
          PlaceholderOptions = "OPTIONS"
          PlaceholderCommand = "COMMAND"
          HelpShort = "Print help (see more with '--help')"
          HelpLong = "Print help (see a summary with '-h')"
          HelpVersion = "Print version"
          HelpSubcommand = "Print this message or the help of the given subcommand(s)"
          NoteDefault = fun d -> "[default: " + d + "]"
          NoteDefaultMissing = fun d -> "[default missing: " + d + "]"
          NoteEnv = fun e -> "[env: " + e + "]"
          NoteConfig = fun k -> "[config: " + k + "]"
          NotePossibleValues = fun vs -> "[possible values: " + String.concat ", " vs + "]"
          NoteDeprecated = "[deprecated]"
          NoteDeprecatedValue = fun v -> v + " (deprecated)"
          NoteDefaultCommand = "(default)"
          LabelError = "error:"
          LabelTip = "tip:"
          LabelWarning = "warning:"
          ErrInvalidDefinition = fun m -> "invalid command definition: " + m
          ErrRequired = fun _ -> "the following required arguments were not provided:"
          ErrUnexpectedArgument = fun a -> "unexpected argument '" + a + "' found"
          ErrUnrecognizedSubcommand = fun a -> "unrecognized subcommand '" + a + "'"
          ErrAmbiguousSubcommand = fun a cs -> "the subcommand '" + a + "' is ambiguous; it could be " + quoted cs
          ErrAmbiguousArgument = fun a cs -> "the argument '" + a + "' is ambiguous; it could be " + quoted cs
          ErrResponseFile = fun p r -> "response file '" + p + "': " + r
          ErrValueRequired = fun a -> "a value is required for '" + a + "' but none was supplied"
          ErrInvalidValue = fun a v r -> "invalid value '" + v + "' for '" + a + "': " + r
          ErrUnexpectedValue = fun a v -> "unexpected value '" + v + "' for '" + a + "' found; no more were expected"
          ErrMoreValues = fun a -> "more values required for '" + a + "'"
          ErrEqualsNeeded = fun a -> "equal sign is needed when assigning a value to '" + a + "'"
          ErrConflict = fun a o -> "the argument '" + a + "' cannot be used with '" + o + "'"
          ErrRequiresAlso = fun a r -> "the argument '" + a + "' requires '" + r + "' to also be provided"
          ErrRequiredIf = fun a r -> "the argument '" + a + "' is " + r
          ErrExclusive = fun a -> "the argument '" + a + "' cannot be used with one or more of the other specified arguments"
          ErrSubcommandRequired = "a subcommand is required but one was not provided"
          ErrGroupConflict = fun g -> "the arguments in group '" + g + "' cannot be used together"
          ErrGroupRequired = fun g -> "one of the arguments in group '" + g + "' is required"
          ErrUnknownConfigKey = fun k o -> "unknown key '" + k + "' in config " + o
          TipSimilarArgument = fun s -> "a similar argument exists: '" + s + "'"
          TipSimilarSubcommand = fun s -> "a similar subcommand exists: '" + s + "'"
          TipSimilarValue = fun s -> "a similar value exists: '" + s + "'"
          TipSimilarKey = fun s -> "a similar key exists: '" + s + "'"
          TipPassAsValue = fun f -> "to pass '" + f + "' as a value, use '-- " + f + "'"
          TipUse = fun s -> "use '" + s + "'"
          WhyFromEnv = fun n r -> "from environment variable " + n + ": " + r
          WhyFromConfig = fun o k r -> "from config " + o + " (key '" + k + "'): " + r
          WhyDefault = fun r -> "default value: " + r
          WhyDefaultMissing = fun r -> "default missing value: " + r
          WhyExpectedBool = "expected true or false"
          WhyExpectedNumber = "expected a number"
          WhyExpectedSingle = "expected a single value, found a list"
          WhyNotAccepted = "not an accepted value"
          WhyExpectedOneOf = fun vs -> "expected one of: " + String.concat ", " vs
          WhyRequiredWhen = fun c -> "required when " + c
          WhyRequiredUnless = fun c -> "required unless " + c
          WhyIs = fun pairs -> pairs |> List.map (fun (n, v) -> "'" + n + "' is '" + v + "'") |> String.concat " and "
          WhyGiven =
            fun names ->
                let q = names |> List.map (fun n -> "'" + n + "'")
                match q with
                | [ one ] -> one + " is given"
                | [ x; y ] -> "both " + x + " and " + y + " are given"
                | _ -> (q |> List.take (q.Length - 1) |> String.concat ", ") + " and " + List.last q + " are all given"
          WhyIncludesItself = "includes itself"
          WhyTooDeep = fun n -> "is nested more than " + string n + " deep"
          WhyUnreadable = "cannot be read"
          WarnDeprecated =
            fun subject message replacement ->
                let msg = if message = "" then "" else ": " + message
                let repl =
                    match replacement with
                    | Some r -> (if msg = "" then ": use '" else "; use '") + r + "' instead"
                    | None -> ""
                subject + " is deprecated" + msg + repl
          SubjectArgument = fun a -> "argument '" + a + "'"
          SubjectAlias = fun used a -> "alias '" + used + "' of '" + a + "'"
          SubjectSubcommand = fun s -> "subcommand '" + s + "'"
          SubjectSubcommandAlias = fun tok s -> "alias '" + tok + "' of subcommand '" + s + "'"
          SubjectValue = fun v a -> "value '" + v + "' of '" + a + "'"
          SubjectEnvArgument = fun a n -> "argument '" + a + "' (from environment variable " + n + ")"
          CompletionShellHelp = "The shell to generate the script for"
          CompletionInstructionsHelp = "Print how to install the script instead of the script"
          CompletionInstalling = "Installing:"
          CompletionAbout = "Generate the autocompletion script for the specified shell" }

