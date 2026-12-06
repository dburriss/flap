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
      CompletionAbout: string
      // --- the `plugin` management subcommand (`Plugins.enable`) ---
      /// The description of the subcommand and of each of its subcommands.
      PluginAbout: string
      PluginListAbout: string
      PluginDescribeAbout: string
      PluginExecAbout: string
      PluginInstallAbout: string
      PluginUpgradeAbout: string
      PluginRemoveAbout: string
      /// The help of the arguments: the plugin name, `--output`, `--refresh`, the words passed to a plugin, the
      /// source of `install`, `--pin`, `--force` and `--all`.
      PluginNameHelp: string
      PluginOutputHelp: string
      PluginRefreshHelp: string
      PluginExecArgsHelp: string
      PluginSourceHelp: string
      PluginPinHelp: string
      PluginForceHelp: string
      PluginAllHelp: string
      // --- `plugin list` ---
      PluginColName: string
      PluginColVersion: string
      PluginColSource: string
      PluginColPath: string
      PluginColDescribes: string
      PluginColNotes: string
      PluginYes: string
      PluginNo: string
      PluginNoneFound: string
      /// The other copies of the same plugin that are not run; the argument is their paths.
      PluginNoteShadows: string list -> string
      /// A Windows script found while `windowsScripts` is off; the argument is its path.
      PluginNotEnabled: string -> string
      // --- results of `plugin install`, `upgrade` and `remove` ---
      /// Plugin name, source.
      PluginInstalled: string -> string -> string
      PluginUpgraded: string -> string
      PluginRemoved: string -> string
      PluginNothingToUpgrade: string
      /// Plugin name: installed, but it did not answer `--flap-describe`.
      PluginNoDescribe: string -> string
      // --- errors of the management subcommand (after the `error:` label) ---
      /// Source: the file does not exist.
      PluginErrNoFile: string -> string
      PluginErrNoManaged: string
      PluginErrNoInstaller: string -> string
      /// The installer's name.
      PluginErrNoPin: string -> string
      /// The text a plugin name could not be made from.
      PluginErrName: string -> string
      PluginErrBuiltin: string -> string
      PluginErrExists: string -> string
      /// Source, reason.
      PluginErrFetch: string -> string -> string
      /// Reason.
      PluginErrIo: string -> string
      PluginErrNotFound: string -> string
      PluginErrNotManaged: string -> string
      PluginErrNoSource: string -> string
      PluginErrUpgradeWhat: string
      PluginErrNoAnswer: string -> string }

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
          CompletionAbout = "Generate the autocompletion script for the specified shell"
          PluginAbout = "Manage plugins"
          PluginListAbout = "List the plugins that were found"
          PluginDescribeAbout = "Show what a plugin says about itself"
          PluginExecAbout = "Run a plugin, even when a built-in command has the same name"
          PluginInstallAbout = "Install a plugin into the managed folder"
          PluginUpgradeAbout = "Fetch installed plugins again from where they came from"
          PluginRemoveAbout = "Remove an installed plugin"
          PluginNameHelp = "The name of the plugin"
          PluginOutputHelp = "How to print the list"
          PluginRefreshHelp = "Ask the plugin to describe itself again and keep the answer"
          PluginExecArgsHelp = "The arguments to pass to the plugin"
          PluginSourceHelp = "Where the plugin comes from, such as the path of a file"
          PluginPinHelp = "Install this version or reference"
          PluginForceHelp = "Replace a plugin that is already installed"
          PluginAllHelp = "Upgrade every installed plugin"
          PluginColName = "Name"
          PluginColVersion = "Version"
          PluginColSource = "Source"
          PluginColPath = "Path"
          PluginColDescribes = "Describes itself"
          PluginColNotes = "Notes"
          PluginYes = "yes"
          PluginNo = "no"
          PluginNoneFound = "No plugins found."
          PluginNoteShadows = fun paths -> "shadows " + String.concat ", " paths
          PluginNotEnabled = fun path -> "found but not enabled: " + path
          PluginInstalled = fun name source -> "Installed plugin '" + name + "' from " + source
          PluginUpgraded = fun name -> "Upgraded plugin '" + name + "'"
          PluginRemoved = fun name -> "Removed plugin '" + name + "'"
          PluginNothingToUpgrade = "No installed plugins to upgrade."
          PluginNoDescribe = fun name -> "plugin '" + name + "' does not describe itself, so help and completions list it by name only"
          PluginErrNoFile = fun source -> "there is no file '" + source + "'"
          PluginErrNoManaged = "there is no folder for installed plugins"
          PluginErrNoInstaller = fun source -> "do not know how to install '" + source + "'"
          PluginErrNoPin = fun installer -> "installing from a " + installer + " cannot be pinned"
          PluginErrName = fun source -> "cannot make a plugin name from '" + source + "'"
          PluginErrBuiltin = fun name -> "'" + name + "' is a built-in command, so a plugin of that name would never run"
          PluginErrExists = fun name -> "plugin '" + name + "' is already installed (replace it with --force)"
          PluginErrFetch = fun source reason -> "cannot install '" + source + "': " + reason
          PluginErrIo = fun reason -> "cannot change the installed plugins: " + reason
          PluginErrNotFound = fun name -> "there is no plugin named '" + name + "'"
          PluginErrNotManaged = fun name -> "plugin '" + name + "' was not installed with this command"
          PluginErrNoSource = fun name -> "plugin '" + name + "' has no recorded source to upgrade from"
          PluginErrUpgradeWhat = "give the name of a plugin, or --all"
          PluginErrNoAnswer = fun name -> "plugin '" + name + "' did not describe itself" }


    let private ofList (xs: string list) = String.concat ", " xs

    /// Dutch. Written for Flap and checked for completeness by a test; a native speaker's corrections are welcome.
    let dutch : Messages =
        { HeadingUsage = "Gebruik"
          HeadingArguments = "Argumenten"
          HeadingOptions = "Opties"
          HeadingCommands = "Opdrachten"
          HeadingExamples = "Voorbeelden"
          HeadingPossibleValues = "Mogelijke waarden"
          HeadingColon = ":"
          HeadingDefaultCommand = fun name -> "Opties van de standaardopdracht '" + name + "'"
          PlaceholderOptions = "OPTIES"
          PlaceholderCommand = "OPDRACHT"
          HelpShort = "Toon hulp (meer met '--help')"
          HelpLong = "Toon hulp (een samenvatting met '-h')"
          HelpVersion = "Toon de versie"
          HelpSubcommand = "Toon dit bericht of de hulp van de opgegeven subopdracht(en)"
          NoteDefault = fun d -> "[standaard: " + d + "]"
          NoteDefaultMissing = fun d -> "[standaard zonder waarde: " + d + "]"
          NoteEnv = fun e -> "[omgeving: " + e + "]"
          NoteConfig = fun k -> "[configuratie: " + k + "]"
          NotePossibleValues = fun vs -> "[mogelijke waarden: " + ofList vs + "]"
          NoteDeprecated = "[verouderd]"
          NoteDeprecatedValue = fun v -> v + " (verouderd)"
          NoteDefaultCommand = "(standaard)"
          LabelError = "fout:"
          LabelTip = "tip:"
          LabelWarning = "waarschuwing:"
          ErrInvalidDefinition = fun m -> "ongeldige opdrachtdefinitie: " + m
          ErrRequired =
            fun n ->
                if n = 1 then "het volgende verplichte argument is niet opgegeven:"
                else "de volgende verplichte argumenten zijn niet opgegeven:"
          ErrUnexpectedArgument = fun a -> "onverwacht argument '" + a + "' gevonden"
          ErrUnrecognizedSubcommand = fun a -> "onbekende subopdracht '" + a + "'"
          ErrAmbiguousSubcommand = fun a cs -> "de subopdracht '" + a + "' is dubbelzinnig; het kan " + quoted cs + " zijn"
          ErrAmbiguousArgument = fun a cs -> "het argument '" + a + "' is dubbelzinnig; het kan " + quoted cs + " zijn"
          ErrResponseFile = fun p r -> "responsbestand '" + p + "': " + r
          ErrValueRequired = fun a -> "voor '" + a + "' is een waarde vereist, maar er is er geen opgegeven"
          ErrInvalidValue = fun a v r -> "ongeldige waarde '" + v + "' voor '" + a + "': " + r
          ErrUnexpectedValue = fun a v -> "onverwachte waarde '" + v + "' voor '" + a + "' gevonden; er werden er geen meer verwacht"
          ErrMoreValues = fun a -> "voor '" + a + "' zijn meer waarden vereist"
          ErrEqualsNeeded = fun a -> "een gelijkteken is nodig om een waarde aan '" + a + "' toe te kennen"
          ErrConflict = fun a o -> "het argument '" + a + "' kan niet samen met '" + o + "' worden gebruikt"
          ErrRequiresAlso = fun a r -> "het argument '" + a + "' vereist dat ook '" + r + "' wordt opgegeven"
          ErrRequiredIf = fun a r -> "het argument '" + a + "' is " + r
          ErrExclusive = fun a -> "het argument '" + a + "' kan niet samen met een of meer van de andere opgegeven argumenten worden gebruikt"
          ErrSubcommandRequired = "een subopdracht is vereist, maar er is er geen opgegeven"
          ErrGroupConflict = fun g -> "de argumenten in groep '" + g + "' kunnen niet samen worden gebruikt"
          ErrGroupRequired = fun g -> "een van de argumenten in groep '" + g + "' is vereist"
          ErrUnknownConfigKey = fun k o -> "onbekende sleutel '" + k + "' in configuratie " + o
          TipSimilarArgument = fun s -> "er bestaat een vergelijkbaar argument: '" + s + "'"
          TipSimilarSubcommand = fun s -> "er bestaat een vergelijkbare subopdracht: '" + s + "'"
          TipSimilarValue = fun s -> "er bestaat een vergelijkbare waarde: '" + s + "'"
          TipSimilarKey = fun s -> "er bestaat een vergelijkbare sleutel: '" + s + "'"
          TipPassAsValue = fun f -> "gebruik '-- " + f + "' om '" + f + "' als waarde door te geven"
          TipUse = fun s -> "gebruik '" + s + "'"
          WhyFromEnv = fun n r -> "uit omgevingsvariabele " + n + ": " + r
          WhyFromConfig = fun o k r -> "uit configuratie " + o + " (sleutel '" + k + "'): " + r
          WhyDefault = fun r -> "standaardwaarde: " + r
          WhyDefaultMissing = fun r -> "standaardwaarde zonder waarde: " + r
          WhyExpectedBool = "true of false verwacht"
          WhyExpectedNumber = "een getal verwacht"
          WhyExpectedSingle = "één waarde verwacht, maar een lijst gevonden"
          WhyNotAccepted = "geen geaccepteerde waarde"
          WhyExpectedOneOf = fun vs -> "een van deze verwacht: " + ofList vs
          WhyRequiredWhen = fun c -> "verplicht wanneer " + c
          WhyRequiredUnless = fun c -> "verplicht tenzij " + c
          WhyIs = fun pairs -> pairs |> List.map (fun (n, v) -> "'" + n + "' gelijk is aan '" + v + "'") |> String.concat " en "
          WhyGiven =
            fun names ->
                let q = names |> List.map (fun n -> "'" + n + "'")
                match q with
                | [ one ] -> one + " is opgegeven"
                | [ x; y ] -> "zowel " + x + " als " + y + " zijn opgegeven"
                | _ -> (q |> List.take (q.Length - 1) |> String.concat ", ") + " en " + List.last q + " allemaal zijn opgegeven"
          WhyIncludesItself = "bevat zichzelf"
          WhyTooDeep = fun n -> "is dieper dan " + string n + " niveaus genest"
          WhyUnreadable = "kan niet worden gelezen"
          WarnDeprecated =
            fun subject message replacement ->
                let msg = if message = "" then "" else ": " + message
                let repl =
                    match replacement with
                    | Some r -> (if msg = "" then ": gebruik '" else "; gebruik '") + r + "' in plaats daarvan"
                    | None -> ""
                subject + " is verouderd" + msg + repl
          SubjectArgument = fun a -> "argument '" + a + "'"
          SubjectAlias = fun used a -> "alias '" + used + "' van '" + a + "'"
          SubjectSubcommand = fun s -> "subopdracht '" + s + "'"
          SubjectSubcommandAlias = fun tok s -> "alias '" + tok + "' van subopdracht '" + s + "'"
          SubjectValue = fun v a -> "waarde '" + v + "' van '" + a + "'"
          SubjectEnvArgument = fun a n -> "argument '" + a + "' (uit omgevingsvariabele " + n + ")"
          CompletionShellHelp = "De shell waarvoor het script wordt gegenereerd"
          CompletionInstructionsHelp = "Toon hoe het script wordt geïnstalleerd in plaats van het script"
          CompletionInstalling = "Installeren:"
          CompletionAbout = "Genereer het aanvulscript voor de opgegeven shell"
          PluginAbout = "Beheer plug-ins"
          PluginListAbout = "Toon de gevonden plug-ins"
          PluginDescribeAbout = "Toon wat een plug-in over zichzelf zegt"
          PluginExecAbout = "Voer een plug-in uit, ook als een ingebouwde opdracht dezelfde naam heeft"
          PluginInstallAbout = "Installeer een plug-in in de beheerde map"
          PluginUpgradeAbout = "Haal geïnstalleerde plug-ins opnieuw op uit hun bron"
          PluginRemoveAbout = "Verwijder een geïnstalleerde plug-in"
          PluginNameHelp = "De naam van de plug-in"
          PluginOutputHelp = "Hoe de lijst wordt getoond"
          PluginRefreshHelp = "Laat de plug-in zichzelf opnieuw beschrijven en bewaar het antwoord"
          PluginExecArgsHelp = "De argumenten voor de plug-in"
          PluginSourceHelp = "Waar de plug-in vandaan komt, zoals het pad van een bestand"
          PluginPinHelp = "Installeer deze versie of referentie"
          PluginForceHelp = "Vervang een plug-in die al is geïnstalleerd"
          PluginAllHelp = "Werk elke geïnstalleerde plug-in bij"
          PluginColName = "Naam"
          PluginColVersion = "Versie"
          PluginColSource = "Bron"
          PluginColPath = "Pad"
          PluginColDescribes = "Beschrijft zichzelf"
          PluginColNotes = "Opmerkingen"
          PluginYes = "ja"
          PluginNo = "nee"
          PluginNoneFound = "Geen plug-ins gevonden."
          PluginNoteShadows = fun paths -> "overschaduwt " + String.concat ", " paths
          PluginNotEnabled = fun path -> "gevonden maar niet ingeschakeld: " + path
          PluginInstalled = fun name source -> "Plug-in '" + name + "' geïnstalleerd uit " + source
          PluginUpgraded = fun name -> "Plug-in '" + name + "' bijgewerkt"
          PluginRemoved = fun name -> "Plug-in '" + name + "' verwijderd"
          PluginNothingToUpgrade = "Geen geïnstalleerde plug-ins om bij te werken."
          PluginNoDescribe = fun name -> "plug-in '" + name + "' beschrijft zichzelf niet, dus help en aanvullingen tonen alleen de naam"
          PluginErrNoFile = fun source -> "er is geen bestand '" + source + "'"
          PluginErrNoManaged = "er is geen map voor geïnstalleerde plug-ins"
          PluginErrNoInstaller = fun source -> "weet niet hoe '" + source + "' wordt geïnstalleerd"
          PluginErrNoPin = fun installer -> "installeren uit een " + installer + " kan niet worden vastgezet"
          PluginErrName = fun source -> "kan geen plug-innaam maken van '" + source + "'"
          PluginErrBuiltin = fun name -> "'" + name + "' is een ingebouwde opdracht, dus een plug-in met die naam zou nooit draaien"
          PluginErrExists = fun name -> "plug-in '" + name + "' is al geïnstalleerd (vervang met --force)"
          PluginErrFetch = fun source reason -> "kan '" + source + "' niet installeren: " + reason
          PluginErrIo = fun reason -> "kan de geïnstalleerde plug-ins niet wijzigen: " + reason
          PluginErrNotFound = fun name -> "er is geen plug-in met de naam '" + name + "'"
          PluginErrNotManaged = fun name -> "plug-in '" + name + "' is niet met deze opdracht geïnstalleerd"
          PluginErrNoSource = fun name -> "plug-in '" + name + "' heeft geen bewaarde bron om uit bij te werken"
          PluginErrUpgradeWhat = "geef de naam van een plug-in, of --all"
          PluginErrNoAnswer = fun name -> "plug-in '" + name + "' beschreef zichzelf niet" }

    /// German. Written for Flap and checked for completeness by a test; a native speaker's corrections are welcome.
    let german : Messages =
        { HeadingUsage = "Verwendung"
          HeadingArguments = "Argumente"
          HeadingOptions = "Optionen"
          HeadingCommands = "Befehle"
          HeadingExamples = "Beispiele"
          HeadingPossibleValues = "Mögliche Werte"
          HeadingColon = ":"
          HeadingDefaultCommand = fun name -> "Optionen des Standardbefehls '" + name + "'"
          PlaceholderOptions = "OPTIONEN"
          PlaceholderCommand = "BEFEHL"
          HelpShort = "Hilfe anzeigen (mehr mit '--help')"
          HelpLong = "Hilfe anzeigen (eine Zusammenfassung mit '-h')"
          HelpVersion = "Version anzeigen"
          HelpSubcommand = "Diese Meldung oder die Hilfe der angegebenen Unterbefehle anzeigen"
          NoteDefault = fun d -> "[Standard: " + d + "]"
          NoteDefaultMissing = fun d -> "[Standard ohne Wert: " + d + "]"
          NoteEnv = fun e -> "[Umgebung: " + e + "]"
          NoteConfig = fun k -> "[Konfiguration: " + k + "]"
          NotePossibleValues = fun vs -> "[mögliche Werte: " + ofList vs + "]"
          NoteDeprecated = "[veraltet]"
          NoteDeprecatedValue = fun v -> v + " (veraltet)"
          NoteDefaultCommand = "(Standard)"
          LabelError = "Fehler:"
          LabelTip = "Tipp:"
          LabelWarning = "Warnung:"
          ErrInvalidDefinition = fun m -> "ungültige Befehlsdefinition: " + m
          ErrRequired =
            fun n ->
                if n = 1 then "das folgende erforderliche Argument wurde nicht angegeben:"
                else "die folgenden erforderlichen Argumente wurden nicht angegeben:"
          ErrUnexpectedArgument = fun a -> "unerwartetes Argument '" + a + "' gefunden"
          ErrUnrecognizedSubcommand = fun a -> "unbekannter Unterbefehl '" + a + "'"
          ErrAmbiguousSubcommand = fun a cs -> "der Unterbefehl '" + a + "' ist mehrdeutig; gemeint sein könnte " + quoted cs
          ErrAmbiguousArgument = fun a cs -> "das Argument '" + a + "' ist mehrdeutig; gemeint sein könnte " + quoted cs
          ErrResponseFile = fun p r -> "Antwortdatei '" + p + "': " + r
          ErrValueRequired = fun a -> "für '" + a + "' ist ein Wert erforderlich, es wurde aber keiner angegeben"
          ErrInvalidValue = fun a v r -> "ungültiger Wert '" + v + "' für '" + a + "': " + r
          ErrUnexpectedValue = fun a v -> "unerwarteter Wert '" + v + "' für '" + a + "' gefunden; es wurden keine weiteren erwartet"
          ErrMoreValues = fun a -> "für '" + a + "' sind weitere Werte erforderlich"
          ErrEqualsNeeded = fun a -> "beim Zuweisen eines Werts an '" + a + "' ist ein Gleichheitszeichen nötig"
          ErrConflict = fun a o -> "das Argument '" + a + "' kann nicht zusammen mit '" + o + "' verwendet werden"
          ErrRequiresAlso = fun a r -> "das Argument '" + a + "' erfordert, dass auch '" + r + "' angegeben wird"
          ErrRequiredIf = fun a r -> "das Argument '" + a + "' ist " + r
          ErrExclusive = fun a -> "das Argument '" + a + "' kann nicht mit einem oder mehreren der anderen angegebenen Argumente verwendet werden"
          ErrSubcommandRequired = "ein Unterbefehl ist erforderlich, es wurde aber keiner angegeben"
          ErrGroupConflict = fun g -> "die Argumente in der Gruppe '" + g + "' können nicht zusammen verwendet werden"
          ErrGroupRequired = fun g -> "eines der Argumente in der Gruppe '" + g + "' ist erforderlich"
          ErrUnknownConfigKey = fun k o -> "unbekannter Schlüssel '" + k + "' in der Konfiguration " + o
          TipSimilarArgument = fun s -> "ein ähnliches Argument existiert: '" + s + "'"
          TipSimilarSubcommand = fun s -> "ein ähnlicher Unterbefehl existiert: '" + s + "'"
          TipSimilarValue = fun s -> "ein ähnlicher Wert existiert: '" + s + "'"
          TipSimilarKey = fun s -> "ein ähnlicher Schlüssel existiert: '" + s + "'"
          TipPassAsValue = fun f -> "um '" + f + "' als Wert zu übergeben, verwende '-- " + f + "'"
          TipUse = fun s -> "verwende '" + s + "'"
          WhyFromEnv = fun n r -> "aus der Umgebungsvariable " + n + ": " + r
          WhyFromConfig = fun o k r -> "aus der Konfiguration " + o + " (Schlüssel '" + k + "'): " + r
          WhyDefault = fun r -> "Standardwert: " + r
          WhyDefaultMissing = fun r -> "Standardwert ohne Wert: " + r
          WhyExpectedBool = "true oder false erwartet"
          WhyExpectedNumber = "eine Zahl erwartet"
          WhyExpectedSingle = "ein einzelner Wert erwartet, aber eine Liste gefunden"
          WhyNotAccepted = "kein zulässiger Wert"
          WhyExpectedOneOf = fun vs -> "einer von diesen erwartet: " + ofList vs
          WhyRequiredWhen = fun c -> "erforderlich, wenn " + c
          WhyRequiredUnless = fun c -> "erforderlich, sofern nicht " + c
          WhyIs = fun pairs -> pairs |> List.map (fun (n, v) -> "'" + n + "' den Wert '" + v + "' hat") |> String.concat " und "
          WhyGiven =
            fun names ->
                let q = names |> List.map (fun n -> "'" + n + "'")
                match q with
                | [ one ] -> one + " angegeben ist"
                | [ x; y ] -> "sowohl " + x + " als auch " + y + " angegeben sind"
                | _ -> (q |> List.take (q.Length - 1) |> String.concat ", ") + " und " + List.last q + " alle angegeben sind"
          WhyIncludesItself = "enthält sich selbst"
          WhyTooDeep = fun n -> "ist mehr als " + string n + " Ebenen tief verschachtelt"
          WhyUnreadable = "kann nicht gelesen werden"
          WarnDeprecated =
            fun subject message replacement ->
                let msg = if message = "" then "" else ": " + message
                let repl =
                    match replacement with
                    | Some r -> (if msg = "" then ": verwende stattdessen '" else "; verwende stattdessen '") + r + "'"
                    | None -> ""
                subject + " ist veraltet" + msg + repl
          SubjectArgument = fun a -> "Argument '" + a + "'"
          SubjectAlias = fun used a -> "Alias '" + used + "' von '" + a + "'"
          SubjectSubcommand = fun s -> "Unterbefehl '" + s + "'"
          SubjectSubcommandAlias = fun tok s -> "Alias '" + tok + "' von Unterbefehl '" + s + "'"
          SubjectValue = fun v a -> "Wert '" + v + "' von '" + a + "'"
          SubjectEnvArgument = fun a n -> "Argument '" + a + "' (aus der Umgebungsvariable " + n + ")"
          CompletionShellHelp = "Die Shell, für die das Skript erzeugt wird"
          CompletionInstructionsHelp = "Zeigen, wie das Skript installiert wird, statt des Skripts"
          CompletionInstalling = "Installation:"
          CompletionAbout = "Das Vervollständigungsskript für die angegebene Shell erzeugen"
          PluginAbout = "Plugins verwalten"
          PluginListAbout = "Die gefundenen Plugins anzeigen"
          PluginDescribeAbout = "Anzeigen, was ein Plugin über sich selbst sagt"
          PluginExecAbout = "Ein Plugin ausführen, auch wenn ein eingebauter Befehl denselben Namen hat"
          PluginInstallAbout = "Ein Plugin im verwalteten Ordner installieren"
          PluginUpgradeAbout = "Installierte Plugins erneut aus ihrer Quelle holen"
          PluginRemoveAbout = "Ein installiertes Plugin entfernen"
          PluginNameHelp = "Der Name des Plugins"
          PluginOutputHelp = "Wie die Liste ausgegeben wird"
          PluginRefreshHelp = "Das Plugin sich erneut beschreiben lassen und die Antwort behalten"
          PluginExecArgsHelp = "Die Argumente für das Plugin"
          PluginSourceHelp = "Woher das Plugin stammt, etwa der Pfad einer Datei"
          PluginPinHelp = "Diese Version oder Referenz installieren"
          PluginForceHelp = "Ein bereits installiertes Plugin ersetzen"
          PluginAllHelp = "Jedes installierte Plugin aktualisieren"
          PluginColName = "Name"
          PluginColVersion = "Version"
          PluginColSource = "Quelle"
          PluginColPath = "Pfad"
          PluginColDescribes = "Beschreibt sich"
          PluginColNotes = "Hinweise"
          PluginYes = "ja"
          PluginNo = "nein"
          PluginNoneFound = "Keine Plugins gefunden."
          PluginNoteShadows = fun paths -> "verdeckt " + String.concat ", " paths
          PluginNotEnabled = fun path -> "gefunden, aber nicht aktiviert: " + path
          PluginInstalled = fun name source -> "Plugin '" + name + "' aus " + source + " installiert"
          PluginUpgraded = fun name -> "Plugin '" + name + "' aktualisiert"
          PluginRemoved = fun name -> "Plugin '" + name + "' entfernt"
          PluginNothingToUpgrade = "Keine installierten Plugins zum Aktualisieren."
          PluginNoDescribe = fun name -> "Plugin '" + name + "' beschreibt sich nicht, daher zeigen Hilfe und Vervollständigung nur den Namen"
          PluginErrNoFile = fun source -> "es gibt keine Datei '" + source + "'"
          PluginErrNoManaged = "es gibt keinen Ordner für installierte Plugins"
          PluginErrNoInstaller = fun source -> "weiß nicht, wie '" + source + "' installiert wird"
          PluginErrNoPin = fun installer -> "die Installation aus einer " + installer + " kann nicht festgelegt werden"
          PluginErrName = fun source -> "aus '" + source + "' lässt sich kein Plugin-Name bilden"
          PluginErrBuiltin = fun name -> "'" + name + "' ist ein eingebauter Befehl, ein Plugin dieses Namens würde nie ausgeführt"
          PluginErrExists = fun name -> "Plugin '" + name + "' ist bereits installiert (mit --force ersetzen)"
          PluginErrFetch = fun source reason -> "'" + source + "' kann nicht installiert werden: " + reason
          PluginErrIo = fun reason -> "die installierten Plugins lassen sich nicht ändern: " + reason
          PluginErrNotFound = fun name -> "es gibt kein Plugin namens '" + name + "'"
          PluginErrNotManaged = fun name -> "Plugin '" + name + "' wurde nicht mit diesem Befehl installiert"
          PluginErrNoSource = fun name -> "für Plugin '" + name + "' ist keine Quelle zum Aktualisieren gespeichert"
          PluginErrUpgradeWhat = "den Namen eines Plugins angeben, oder --all"
          PluginErrNoAnswer = fun name -> "Plugin '" + name + "' hat sich nicht beschrieben" }

    /// The languages with built-in messages, by their two-letter code: `en`, `nl`, `de`.
    let all : (string * Messages) list = [ "en", english; "nl", dutch; "de", german ]

    /// The codes of `all`.
    let names : string list = all |> List.map fst

    /// The built-in messages for a language or locale name: `nl`, `nl-NL` (a .NET culture name such as
    /// `CultureInfo.CurrentUICulture.Name`), `nl_NL.UTF-8` (a POSIX locale), case-insensitive; only the language
    /// counts. `None` for a language without built-in messages, and for `C`, `POSIX` and the empty name.
    let tryFind (name: string) : Messages option =
        let cut (c: char) (s: string) =
            match s.IndexOf c with
            | -1 -> s
            | i -> s.Substring(0, i)
        let language = name.Trim().ToLowerInvariant() |> cut '.' |> cut '@' |> cut '_' |> cut '-'
        all |> List.tryFind (fun (code, _) -> code = language) |> Option.map snd

    /// The messages for the language the locale variables name: the first of `LC_ALL`, `LC_MESSAGES` and `LANG`
    /// that is set and not empty decides (the POSIX order), through `tryFind`. `None` when none is set or its
    /// language has no built-in messages. `env` looks a variable up, so this is pure; call it with the real
    /// environment at the edge of the program, never from inside parsing.
    let tryFromLocale (env: string -> string option) : Messages option =
        [ "LC_ALL"; "LC_MESSAGES"; "LANG" ]
        |> List.tryPick (fun n -> env n |> Option.filter (fun v -> v.Trim() <> ""))
        |> Option.bind tryFind

    /// `tryFromLocale`, or `english`.
    let fromLocale (env: string -> string option) : Messages = tryFromLocale env |> Option.defaultValue english
