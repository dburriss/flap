namespace Flap

/// The text of the `plugin` management subcommand (`Plugins.enable`): the `Plugin` field of `Messages`.
type PluginMessages =
    { /// The description of the subcommand and of each of its subcommands.
      About: string
      ListAbout: string
      DescribeAbout: string
      ExecAbout: string
      InstallAbout: string
      UpgradeAbout: string
      RemoveAbout: string
      /// The help of the arguments: the plugin name, `--output`, `--refresh`, the words passed to a plugin, the
      /// source of `install`, `--pin`, `--force` and `--all`.
      NameHelp: string
      OutputHelp: string
      RefreshHelp: string
      ExecArgsHelp: string
      SourceHelp: string
      PinHelp: string
      InstallNameHelp: string
      ForceHelp: string
      AllHelp: string
      // --- `plugin list` ---
      ColName: string
      ColVersion: string
      ColSource: string
      ColPath: string
      ColDescribes: string
      ColNotes: string
      Yes: string
      No: string
      NoneFound: string
      /// The other copies of the same plugin that are not run; the argument is their paths.
      NoteShadows: string list -> string
      /// A Windows script found while `windowsScripts` is off; the argument is its path.
      NotEnabled: string -> string
      // --- results of `plugin install`, `upgrade` and `remove` ---
      /// Plugin name, source.
      Installed: string -> string -> string
      Upgraded: string -> string
      Removed: string -> string
      NothingToUpgrade: string
      /// Plugin name: installed, but it did not answer `--flap-describe`.
      NoDescribe: string -> string
      // --- errors of the management subcommand (after the `error:` label) ---
      /// Source: the file does not exist.
      ErrNoFile: string -> string
      ErrNoManaged: string
      ErrNoInstaller: string -> string
      /// The installer's name.
      ErrNoPin: string -> string
      /// The text a plugin name could not be made from.
      ErrName: string -> string
      ErrBadName: string -> string
      ErrRemove: string -> string -> string
      ErrBuiltin: string -> string
      ErrExists: string -> string
      /// Source, reason.
      ErrFetch: string -> string -> string
      /// Reason.
      ErrIo: string -> string
      ErrNotFound: string -> string
      ErrNotManaged: string -> string
      ErrNoSource: string -> string
      ErrUpgradeWhat: string
      ErrNoAnswer: string -> string }

/// The text Flap itself writes: help headings and notes, `error:` and `tip:`, every `ParseError` message, the
/// parser's reasons and tips, deprecation warnings. A plain record of strings and functions (no format strings,
/// no resources), so a translation can reorder the pieces of a sentence and choose a plural from a count, and
/// it works under Native AOT and Fable. `Messages.english` is the default and reproduces Flap's output exactly;
/// set another with `App.messages` on the root command (subcommands use it too). Pure: nothing here reads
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
      /// The text of the `plugin` management subcommand (`Plugins.enable`).
      Plugin: PluginMessages }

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
          Plugin =
            { About = "Manage plugins"
              ListAbout = "List the plugins that were found"
              DescribeAbout = "Show what a plugin says about itself"
              ExecAbout = "Run a plugin, even when a built-in command has the same name"
              InstallAbout = "Install a plugin into the managed folder"
              UpgradeAbout = "Fetch installed plugins again from where they came from"
              RemoveAbout = "Remove an installed plugin"
              NameHelp = "The name of the plugin"
              OutputHelp = "How to print the list"
              RefreshHelp = "Ask the plugin to describe itself again and keep the answer"
              ExecArgsHelp = "The arguments to pass to the plugin"
              SourceHelp = "Where the plugin comes from, such as the path of a file"
              PinHelp = "Install this version or reference"
              InstallNameHelp = "Install it under this plugin name instead of the one the source stands for"
              ForceHelp = "Replace a plugin that is already installed"
              AllHelp = "Upgrade every installed plugin"
              ColName = "Name"
              ColVersion = "Version"
              ColSource = "Source"
              ColPath = "Path"
              ColDescribes = "Describes itself"
              ColNotes = "Notes"
              Yes = "yes"
              No = "no"
              NoneFound = "No plugins found."
              NoteShadows = fun paths -> "shadows " + String.concat ", " paths
              NotEnabled = fun path -> "found but not enabled: " + path
              Installed = fun name source -> "Installed plugin '" + name + "' from " + source
              Upgraded = fun name -> "Upgraded plugin '" + name + "'"
              Removed = fun name -> "Removed plugin '" + name + "'"
              NothingToUpgrade = "No installed plugins to upgrade."
              NoDescribe = fun name -> "plugin '" + name + "' does not describe itself, so help and completions list it by name only"
              ErrNoFile = fun source -> "there is no file '" + source + "'"
              ErrNoManaged = "there is no folder for installed plugins"
              ErrNoInstaller = fun source -> "do not know how to install '" + source + "'"
              ErrNoPin = fun installer -> "installing from a " + installer + " cannot be pinned"
              ErrName = fun source -> "cannot make a plugin name from '" + source + "' (use --name)"
              ErrBadName = fun name -> "'" + name + "' is not a valid plugin name (use a-z, 0-9, '_' and '-')"
              ErrRemove = fun name reason -> "cannot remove '" + name + "': " + reason
              ErrBuiltin = fun name -> "'" + name + "' is a built-in command, so a plugin of that name would never run"
              ErrExists = fun name -> "plugin '" + name + "' is already installed (replace it with --force)"
              ErrFetch = fun source reason -> "cannot install '" + source + "': " + reason
              ErrIo = fun reason -> "cannot change the installed plugins: " + reason
              ErrNotFound = fun name -> "there is no plugin named '" + name + "'"
              ErrNotManaged = fun name -> "plugin '" + name + "' was not installed with this command"
              ErrNoSource = fun name -> "plugin '" + name + "' has no recorded source to upgrade from"
              ErrUpgradeWhat = "give the name of a plugin, or --all"
              ErrNoAnswer = fun name -> "plugin '" + name + "' did not describe itself" } }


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
          Plugin =
            { About = "Beheer plug-ins"
              ListAbout = "Toon de gevonden plug-ins"
              DescribeAbout = "Toon wat een plug-in over zichzelf zegt"
              ExecAbout = "Voer een plug-in uit, ook als een ingebouwde opdracht dezelfde naam heeft"
              InstallAbout = "Installeer een plug-in in de beheerde map"
              UpgradeAbout = "Haal geïnstalleerde plug-ins opnieuw op uit hun bron"
              RemoveAbout = "Verwijder een geïnstalleerde plug-in"
              NameHelp = "De naam van de plug-in"
              OutputHelp = "Hoe de lijst wordt getoond"
              RefreshHelp = "Laat de plug-in zichzelf opnieuw beschrijven en bewaar het antwoord"
              ExecArgsHelp = "De argumenten voor de plug-in"
              SourceHelp = "Waar de plug-in vandaan komt, zoals het pad van een bestand"
              PinHelp = "Installeer deze versie of referentie"
              InstallNameHelp = "Installeer onder deze plug-innaam in plaats van de naam die de bron aangeeft"
              ForceHelp = "Vervang een plug-in die al is geïnstalleerd"
              AllHelp = "Werk elke geïnstalleerde plug-in bij"
              ColName = "Naam"
              ColVersion = "Versie"
              ColSource = "Bron"
              ColPath = "Pad"
              ColDescribes = "Beschrijft zichzelf"
              ColNotes = "Opmerkingen"
              Yes = "ja"
              No = "nee"
              NoneFound = "Geen plug-ins gevonden."
              NoteShadows = fun paths -> "overschaduwt " + String.concat ", " paths
              NotEnabled = fun path -> "gevonden maar niet ingeschakeld: " + path
              Installed = fun name source -> "Plug-in '" + name + "' geïnstalleerd uit " + source
              Upgraded = fun name -> "Plug-in '" + name + "' bijgewerkt"
              Removed = fun name -> "Plug-in '" + name + "' verwijderd"
              NothingToUpgrade = "Geen geïnstalleerde plug-ins om bij te werken."
              NoDescribe = fun name -> "plug-in '" + name + "' beschrijft zichzelf niet, dus help en aanvullingen tonen alleen de naam"
              ErrNoFile = fun source -> "er is geen bestand '" + source + "'"
              ErrNoManaged = "er is geen map voor geïnstalleerde plug-ins"
              ErrNoInstaller = fun source -> "weet niet hoe '" + source + "' wordt geïnstalleerd"
              ErrNoPin = fun installer -> "installeren uit een " + installer + " kan niet worden vastgezet"
              ErrName = fun source -> "kan geen plug-innaam maken van '" + source + "' (gebruik --name)"
              ErrBadName = fun name -> "'" + name + "' is geen geldige plug-innaam (gebruik a-z, 0-9, '_' en '-')"
              ErrRemove = fun name reason -> "kan '" + name + "' niet verwijderen: " + reason
              ErrBuiltin = fun name -> "'" + name + "' is een ingebouwde opdracht, dus een plug-in met die naam zou nooit draaien"
              ErrExists = fun name -> "plug-in '" + name + "' is al geïnstalleerd (vervang met --force)"
              ErrFetch = fun source reason -> "kan '" + source + "' niet installeren: " + reason
              ErrIo = fun reason -> "kan de geïnstalleerde plug-ins niet wijzigen: " + reason
              ErrNotFound = fun name -> "er is geen plug-in met de naam '" + name + "'"
              ErrNotManaged = fun name -> "plug-in '" + name + "' is niet met deze opdracht geïnstalleerd"
              ErrNoSource = fun name -> "plug-in '" + name + "' heeft geen bewaarde bron om uit bij te werken"
              ErrUpgradeWhat = "geef de naam van een plug-in, of --all"
              ErrNoAnswer = fun name -> "plug-in '" + name + "' beschreef zichzelf niet" } }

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
          Plugin =
            { About = "Plugins verwalten"
              ListAbout = "Die gefundenen Plugins anzeigen"
              DescribeAbout = "Anzeigen, was ein Plugin über sich selbst sagt"
              ExecAbout = "Ein Plugin ausführen, auch wenn ein eingebauter Befehl denselben Namen hat"
              InstallAbout = "Ein Plugin im verwalteten Ordner installieren"
              UpgradeAbout = "Installierte Plugins erneut aus ihrer Quelle holen"
              RemoveAbout = "Ein installiertes Plugin entfernen"
              NameHelp = "Der Name des Plugins"
              OutputHelp = "Wie die Liste ausgegeben wird"
              RefreshHelp = "Das Plugin sich erneut beschreiben lassen und die Antwort behalten"
              ExecArgsHelp = "Die Argumente für das Plugin"
              SourceHelp = "Woher das Plugin stammt, etwa der Pfad einer Datei"
              PinHelp = "Diese Version oder Referenz installieren"
              InstallNameHelp = "Unter diesem Plugin-Namen installieren statt unter dem Namen, den die Quelle vorgibt"
              ForceHelp = "Ein bereits installiertes Plugin ersetzen"
              AllHelp = "Jedes installierte Plugin aktualisieren"
              ColName = "Name"
              ColVersion = "Version"
              ColSource = "Quelle"
              ColPath = "Pfad"
              ColDescribes = "Beschreibt sich"
              ColNotes = "Hinweise"
              Yes = "ja"
              No = "nein"
              NoneFound = "Keine Plugins gefunden."
              NoteShadows = fun paths -> "verdeckt " + String.concat ", " paths
              NotEnabled = fun path -> "gefunden, aber nicht aktiviert: " + path
              Installed = fun name source -> "Plugin '" + name + "' aus " + source + " installiert"
              Upgraded = fun name -> "Plugin '" + name + "' aktualisiert"
              Removed = fun name -> "Plugin '" + name + "' entfernt"
              NothingToUpgrade = "Keine installierten Plugins zum Aktualisieren."
              NoDescribe = fun name -> "Plugin '" + name + "' beschreibt sich nicht, daher zeigen Hilfe und Vervollständigung nur den Namen"
              ErrNoFile = fun source -> "es gibt keine Datei '" + source + "'"
              ErrNoManaged = "es gibt keinen Ordner für installierte Plugins"
              ErrNoInstaller = fun source -> "weiß nicht, wie '" + source + "' installiert wird"
              ErrNoPin = fun installer -> "die Installation aus einer " + installer + " kann nicht festgelegt werden"
              ErrName = fun source -> "aus '" + source + "' lässt sich kein Plugin-Name bilden (--name verwenden)"
              ErrBadName = fun name -> "'" + name + "' ist kein gültiger Plugin-Name (a-z, 0-9, '_' und '-' verwenden)"
              ErrRemove = fun name reason -> "'" + name + "' kann nicht entfernt werden: " + reason
              ErrBuiltin = fun name -> "'" + name + "' ist ein eingebauter Befehl, ein Plugin dieses Namens würde nie ausgeführt"
              ErrExists = fun name -> "Plugin '" + name + "' ist bereits installiert (mit --force ersetzen)"
              ErrFetch = fun source reason -> "'" + source + "' kann nicht installiert werden: " + reason
              ErrIo = fun reason -> "die installierten Plugins lassen sich nicht ändern: " + reason
              ErrNotFound = fun name -> "es gibt kein Plugin namens '" + name + "'"
              ErrNotManaged = fun name -> "Plugin '" + name + "' wurde nicht mit diesem Befehl installiert"
              ErrNoSource = fun name -> "für Plugin '" + name + "' ist keine Quelle zum Aktualisieren gespeichert"
              ErrUpgradeWhat = "den Namen eines Plugins angeben, oder --all"
              ErrNoAnswer = fun name -> "Plugin '" + name + "' hat sich nicht beschrieben" } }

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
