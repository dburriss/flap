# Messages reference

`Messages` is the record of text Flap writes itself: help headings and notes, the `error:`, `tip:` and `warning:` labels, every parse error, the parser's reasons and tips, deprecation warnings and the built-in `completion` subcommand's texts. The how-to is [Localise help and errors](../how-to/localise-messages.md).

`Messages.english` is the default and is Flap's output exactly. `Messages.dutch` and `Messages.german` ship with Flap. The source of all three is [`src/Flap/Messages.fs`](../../src/Flap/Messages.fs): copy `english` to start another language.

## Using a record

| Function | Meaning |
|---|---|
| `App.messages m app` | use `m` for help, errors and warnings; subcommands use it too; set it before `App.withCompletionCommand` and `Plugins.enable`, which word their own help when they are added |
| `App.messagesOf app` | the record an app uses (`Messages.english` when none was set) |
| `ParseError.renderMessages m theme e` | draw an error that `Command.tryParse` returned (`ParseError.render e` is the English one); `Command.parse` and `run` do this themselves |
| `Warning.renderMessages m theme w` | draw a deprecation warning from `Matches.warnings` |
| `Messages.english`, `dutch`, `german` | the built-in records |
| `Messages.all`, `Messages.names` | the built-in records by code (`en`, `nl`, `de`) and the codes |
| `Messages.tryFind name` | a record for `nl`, `nl-NL` (a .NET culture name), `nl_NL.UTF-8` (a POSIX locale); case-insensitive, the language counts; `None` for `C`, `POSIX`, an empty name or an unknown language |
| `Messages.fromLocale env` / `tryFromLocale env` | the record for the first of `LC_ALL`, `LC_MESSAGES`, `LANG` that is set and not empty (`env` looks a variable up, so it is pure); `english` / `None` when none matches |

## How a template is written

Every field is a string, or a function ending in a string. A function takes named arguments in the order below, so a translation can reorder them. Arguments are plain names and values; the template adds the quotes.

- A heading has no colon of its own: `HeadingColon` follows every heading and the usage label (English `:`, French ` :`).
- A count is passed where a plural can differ: `ErrRequired` gets the number of missing arguments. English ignores it, because Flap's text is always `arguments`.
- A reason (`Why*`) is passed into the error that frames it (`ErrInvalidValue arg value reason`, `ErrRequiredIf arg reason`), and a list is passed as a list (`ErrAmbiguousSubcommand name candidates`), so the template chooses the separator and the order.
- Colour is not part of the text: the label (`LabelError`) is styled by the theme.

## What is not covered

- The bodies of `Command.check` messages (they are for the developer).
- The reasons of the built-in `Value` parsers (`expected an integer`) and of your own validators and `Arg.help` text, which are yours to translate.
- The per-shell completion install instructions, the problems found while loading config files, and generated man pages, Markdown and the JSON spec.

## Fields

Sample arguments are `‹1›`, `‹2›`, `‹3›`; a count is 2. Generated from the records by `scripts/gen-messages-docs.fsx`.

<!-- fields:start -->

### Help layout

| Field | English | Dutch | German |
|---|---|---|---|
| `HeadingUsage` | `Usage` | `Gebruik` | `Verwendung` |
| `HeadingArguments` | `Arguments` | `Argumenten` | `Argumente` |
| `HeadingOptions` | `Options` | `Opties` | `Optionen` |
| `HeadingCommands` | `Commands` | `Opdrachten` | `Befehle` |
| `HeadingExamples` | `Examples` | `Voorbeelden` | `Beispiele` |
| `HeadingPossibleValues` | `Possible values` | `Mogelijke waarden` | `Mögliche Werte` |
| `HeadingColon` | `:` | `:` | `:` |
| `HeadingDefaultCommand` | `Options of the default command '‹1›'` | `Opties van de standaardopdracht '‹1›'` | `Optionen des Standardbefehls '‹1›'` |

### Usage line

| Field | English | Dutch | German |
|---|---|---|---|
| `PlaceholderOptions` | `OPTIONS` | `OPTIES` | `OPTIONEN` |
| `PlaceholderCommand` | `COMMAND` | `OPDRACHT` | `BEFEHL` |

### Built-in flags and the `help` subcommand

| Field | English | Dutch | German |
|---|---|---|---|
| `HelpShort` | `Print help (see more with '--help')` | `Toon hulp (meer met '--help')` | `Hilfe anzeigen (mehr mit '--help')` |
| `HelpLong` | `Print help (see a summary with '-h')` | `Toon hulp (een samenvatting met '-h')` | `Hilfe anzeigen (eine Zusammenfassung mit '-h')` |
| `HelpVersion` | `Print version` | `Toon de versie` | `Version anzeigen` |
| `HelpSubcommand` | `Print this message or the help of the given subcommand(s)` | `Toon dit bericht of de hulp van de opgegeven subopdracht(en)` | `Diese Meldung oder die Hilfe der angegebenen Unterbefehle anzeigen` |

### Notes after an argument's text

| Field | English | Dutch | German |
|---|---|---|---|
| `NoteDefault` | `[default: ‹1›]` | `[standaard: ‹1›]` | `[Standard: ‹1›]` |
| `NoteDefaultMissing` | `[default missing: ‹1›]` | `[standaard zonder waarde: ‹1›]` | `[Standard ohne Wert: ‹1›]` |
| `NoteEnv` | `[env: ‹1›]` | `[omgeving: ‹1›]` | `[Umgebung: ‹1›]` |
| `NoteConfig` | `[config: ‹1›]` | `[configuratie: ‹1›]` | `[Konfiguration: ‹1›]` |
| `NotePossibleValues` | `[possible values: ‹1›, ‹2›]` | `[mogelijke waarden: ‹1›, ‹2›]` | `[mögliche Werte: ‹1›, ‹2›]` |
| `NoteDeprecated` | `[deprecated]` | `[verouderd]` | `[veraltet]` |
| `NoteDeprecatedValue` | `‹1› (deprecated)` | `‹1› (verouderd)` | `‹1› (veraltet)` |
| `NoteDefaultCommand` | `(default)` | `(standaard)` | `(Standard)` |

### Labels

| Field | English | Dutch | German |
|---|---|---|---|
| `LabelError` | `error:` | `fout:` | `Fehler:` |
| `LabelTip` | `tip:` | `tip:` | `Tipp:` |
| `LabelWarning` | `warning:` | `waarschuwing:` | `Warnung:` |

### Parse errors

| Field | English | Dutch | German |
|---|---|---|---|
| `ErrInvalidDefinition` | `invalid command definition: ‹1›` | `ongeldige opdrachtdefinitie: ‹1›` | `ungültige Befehlsdefinition: ‹1›` |
| `ErrRequired` | `the following required arguments were not provided:` | `de volgende verplichte argumenten zijn niet opgegeven:` | `die folgenden erforderlichen Argumente wurden nicht angegeben:` |
| `ErrUnexpectedArgument` | `unexpected argument '‹1›' found` | `onverwacht argument '‹1›' gevonden` | `unerwartetes Argument '‹1›' gefunden` |
| `ErrUnrecognizedSubcommand` | `unrecognized subcommand '‹1›'` | `onbekende subopdracht '‹1›'` | `unbekannter Unterbefehl '‹1›'` |
| `ErrAmbiguousSubcommand` | `the subcommand '‹1›' is ambiguous; it could be '‹1›', '‹2›'` | `de subopdracht '‹1›' is dubbelzinnig; het kan '‹1›', '‹2›' zijn` | `der Unterbefehl '‹1›' ist mehrdeutig; gemeint sein könnte '‹1›', '‹2›'` |
| `ErrAmbiguousArgument` | `the argument '‹1›' is ambiguous; it could be '‹1›', '‹2›'` | `het argument '‹1›' is dubbelzinnig; het kan '‹1›', '‹2›' zijn` | `das Argument '‹1›' ist mehrdeutig; gemeint sein könnte '‹1›', '‹2›'` |
| `ErrResponseFile` | `response file '‹1›': ‹2›` | `responsbestand '‹1›': ‹2›` | `Antwortdatei '‹1›': ‹2›` |
| `ErrValueRequired` | `a value is required for '‹1›' but none was supplied` | `voor '‹1›' is een waarde vereist, maar er is er geen opgegeven` | `für '‹1›' ist ein Wert erforderlich, es wurde aber keiner angegeben` |
| `ErrInvalidValue` | `invalid value '‹2›' for '‹1›': ‹3›` | `ongeldige waarde '‹2›' voor '‹1›': ‹3›` | `ungültiger Wert '‹2›' für '‹1›': ‹3›` |
| `ErrUnexpectedValue` | `unexpected value '‹2›' for '‹1›' found; no more were expected` | `onverwachte waarde '‹2›' voor '‹1›' gevonden; er werden er geen meer verwacht` | `unerwarteter Wert '‹2›' für '‹1›' gefunden; es wurden keine weiteren erwartet` |
| `ErrMoreValues` | `more values required for '‹1›'` | `voor '‹1›' zijn meer waarden vereist` | `für '‹1›' sind weitere Werte erforderlich` |
| `ErrEqualsNeeded` | `equal sign is needed when assigning a value to '‹1›'` | `een gelijkteken is nodig om een waarde aan '‹1›' toe te kennen` | `beim Zuweisen eines Werts an '‹1›' ist ein Gleichheitszeichen nötig` |
| `ErrConflict` | `the argument '‹1›' cannot be used with '‹2›'` | `het argument '‹1›' kan niet samen met '‹2›' worden gebruikt` | `das Argument '‹1›' kann nicht zusammen mit '‹2›' verwendet werden` |
| `ErrRequiresAlso` | `the argument '‹1›' requires '‹2›' to also be provided` | `het argument '‹1›' vereist dat ook '‹2›' wordt opgegeven` | `das Argument '‹1›' erfordert, dass auch '‹2›' angegeben wird` |
| `ErrRequiredIf` | `the argument '‹1›' is ‹2›` | `het argument '‹1›' is ‹2›` | `das Argument '‹1›' ist ‹2›` |
| `ErrExclusive` | `the argument '‹1›' cannot be used with one or more of the other specified arguments` | `het argument '‹1›' kan niet samen met een of meer van de andere opgegeven argumenten worden gebruikt` | `das Argument '‹1›' kann nicht mit einem oder mehreren der anderen angegebenen Argumente verwendet werden` |
| `ErrSubcommandRequired` | `a subcommand is required but one was not provided` | `een subopdracht is vereist, maar er is er geen opgegeven` | `ein Unterbefehl ist erforderlich, es wurde aber keiner angegeben` |
| `ErrGroupConflict` | `the arguments in group '‹1›' cannot be used together` | `de argumenten in groep '‹1›' kunnen niet samen worden gebruikt` | `die Argumente in der Gruppe '‹1›' können nicht zusammen verwendet werden` |
| `ErrGroupRequired` | `one of the arguments in group '‹1›' is required` | `een van de argumenten in groep '‹1›' is vereist` | `eines der Argumente in der Gruppe '‹1›' ist erforderlich` |
| `ErrUnknownConfigKey` | `unknown key '‹1›' in config ‹2›` | `onbekende sleutel '‹1›' in configuratie ‹2›` | `unbekannter Schlüssel '‹1›' in der Konfiguration ‹2›` |

### Tips

| Field | English | Dutch | German |
|---|---|---|---|
| `TipSimilarArgument` | `a similar argument exists: '‹1›'` | `er bestaat een vergelijkbaar argument: '‹1›'` | `ein ähnliches Argument existiert: '‹1›'` |
| `TipSimilarSubcommand` | `a similar subcommand exists: '‹1›'` | `er bestaat een vergelijkbare subopdracht: '‹1›'` | `ein ähnlicher Unterbefehl existiert: '‹1›'` |
| `TipSimilarValue` | `a similar value exists: '‹1›'` | `er bestaat een vergelijkbare waarde: '‹1›'` | `ein ähnlicher Wert existiert: '‹1›'` |
| `TipSimilarKey` | `a similar key exists: '‹1›'` | `er bestaat een vergelijkbare sleutel: '‹1›'` | `ein ähnlicher Schlüssel existiert: '‹1›'` |
| `TipPassAsValue` | `to pass '‹1›' as a value, use '-- ‹1›'` | `gebruik '-- ‹1›' om '‹1›' als waarde door te geven` | `um '‹1›' als Wert zu übergeben, verwende '-- ‹1›'` |
| `TipUse` | `use '‹1›'` | `gebruik '‹1›'` | `verwende '‹1›'` |

### Reasons the parser gives for a bad value

| Field | English | Dutch | German |
|---|---|---|---|
| `WhyFromEnv` | `from environment variable ‹1›: ‹2›` | `uit omgevingsvariabele ‹1›: ‹2›` | `aus der Umgebungsvariable ‹1›: ‹2›` |
| `WhyFromConfig` | `from config ‹1› (key '‹2›'): ‹3›` | `uit configuratie ‹1› (sleutel '‹2›'): ‹3›` | `aus der Konfiguration ‹1› (Schlüssel '‹2›'): ‹3›` |
| `WhyDefault` | `default value: ‹1›` | `standaardwaarde: ‹1›` | `Standardwert: ‹1›` |
| `WhyDefaultMissing` | `default missing value: ‹1›` | `standaardwaarde zonder waarde: ‹1›` | `Standardwert ohne Wert: ‹1›` |
| `WhyExpectedBool` | `expected true or false` | `true of false verwacht` | `true oder false erwartet` |
| `WhyExpectedNumber` | `expected a number` | `een getal verwacht` | `eine Zahl erwartet` |
| `WhyExpectedSingle` | `expected a single value, found a list` | `één waarde verwacht, maar een lijst gevonden` | `ein einzelner Wert erwartet, aber eine Liste gefunden` |
| `WhyNotAccepted` | `not an accepted value` | `geen geaccepteerde waarde` | `kein zulässiger Wert` |
| `WhyExpectedOneOf` | `expected one of: ‹1›, ‹2›` | `een van deze verwacht: ‹1›, ‹2›` | `einer von diesen erwartet: ‹1›, ‹2›` |
| `WhyRequiredWhen` | `required when ‹1›` | `verplicht wanneer ‹1›` | `erforderlich, wenn ‹1›` |
| `WhyRequiredUnless` | `required unless ‹1›` | `verplicht tenzij ‹1›` | `erforderlich, sofern nicht ‹1›` |
| `WhyIs` | `'‹1›' is '‹2›'` | `'‹1›' gelijk is aan '‹2›'` | `'‹1›' den Wert '‹2›' hat` |
| `WhyGiven` | `both '‹1›' and '‹2›' are given` | `zowel '‹1›' als '‹2›' zijn opgegeven` | `sowohl '‹1›' als auch '‹2›' angegeben sind` |
| `WhyIncludesItself` | `includes itself` | `bevat zichzelf` | `enthält sich selbst` |
| `WhyTooDeep` | `is nested more than 2 deep` | `is dieper dan 2 niveaus genest` | `ist mehr als 2 Ebenen tief verschachtelt` |
| `WhyUnreadable` | `cannot be read` | `kan niet worden gelezen` | `kann nicht gelesen werden` |

### Deprecation warnings

| Field | English | Dutch | German |
|---|---|---|---|
| `WarnDeprecated` | `‹1› is deprecated: ‹2›; use '‹3›' instead` | `‹1› is verouderd: ‹2›; gebruik '‹3›' in plaats daarvan` | `‹1› ist veraltet: ‹2›; verwende stattdessen '‹3›'` |

### What a deprecation warning is about

| Field | English | Dutch | German |
|---|---|---|---|
| `SubjectArgument` | `argument '‹1›'` | `argument '‹1›'` | `Argument '‹1›'` |
| `SubjectAlias` | `alias '‹1›' of '‹2›'` | `alias '‹1›' van '‹2›'` | `Alias '‹1›' von '‹2›'` |
| `SubjectSubcommand` | `subcommand '‹1›'` | `subopdracht '‹1›'` | `Unterbefehl '‹1›'` |
| `SubjectSubcommandAlias` | `alias '‹1›' of subcommand '‹2›'` | `alias '‹1›' van subopdracht '‹2›'` | `Alias '‹1›' von Unterbefehl '‹2›'` |
| `SubjectValue` | `value '‹1›' of '‹2›'` | `waarde '‹1›' van '‹2›'` | `Wert '‹1›' von '‹2›'` |
| `SubjectEnvArgument` | `argument '‹1›' (from environment variable ‹2›)` | `argument '‹1›' (uit omgevingsvariabele ‹2›)` | `Argument '‹1›' (aus der Umgebungsvariable ‹2›)` |

### The `completion` subcommand

| Field | English | Dutch | German |
|---|---|---|---|
| `CompletionShellHelp` | `The shell to generate the script for` | `De shell waarvoor het script wordt gegenereerd` | `Die Shell, für die das Skript erzeugt wird` |
| `CompletionInstructionsHelp` | `Print how to install the script instead of the script` | `Toon hoe het script wordt geïnstalleerd in plaats van het script` | `Zeigen, wie das Skript installiert wird, statt des Skripts` |
| `CompletionInstalling` | `Installing:` | `Installeren:` | `Installation:` |
| `CompletionAbout` | `Generate the autocompletion script for the specified shell` | `Genereer het aanvulscript voor de opgegeven shell` | `Das Vervollständigungsskript für die angegebene Shell erzeugen` |

### The `plugin` management subcommand

| Field | English | Dutch | German |
|---|---|---|---|
| `Plugin.About` | `Manage plugins` | `Beheer plug-ins` | `Plugins verwalten` |
| `Plugin.ListAbout` | `List the plugins that were found` | `Toon de gevonden plug-ins` | `Die gefundenen Plugins anzeigen` |
| `Plugin.DescribeAbout` | `Show what a plugin says about itself` | `Toon wat een plug-in over zichzelf zegt` | `Anzeigen, was ein Plugin über sich selbst sagt` |
| `Plugin.ExecAbout` | `Run a plugin, even when a built-in command has the same name` | `Voer een plug-in uit, ook als een ingebouwde opdracht dezelfde naam heeft` | `Ein Plugin ausführen, auch wenn ein eingebauter Befehl denselben Namen hat` |
| `Plugin.InstallAbout` | `Install a plugin into the managed folder` | `Installeer een plug-in in de beheerde map` | `Ein Plugin im verwalteten Ordner installieren` |
| `Plugin.UpgradeAbout` | `Fetch installed plugins again from where they came from` | `Haal geïnstalleerde plug-ins opnieuw op uit hun bron` | `Installierte Plugins erneut aus ihrer Quelle holen` |
| `Plugin.RemoveAbout` | `Remove an installed plugin` | `Verwijder een geïnstalleerde plug-in` | `Ein installiertes Plugin entfernen` |
| `Plugin.NameHelp` | `The name of the plugin` | `De naam van de plug-in` | `Der Name des Plugins` |
| `Plugin.OutputHelp` | `How to print the list` | `Hoe de lijst wordt getoond` | `Wie die Liste ausgegeben wird` |
| `Plugin.RefreshHelp` | `Ask the plugin to describe itself again and keep the answer` | `Laat de plug-in zichzelf opnieuw beschrijven en bewaar het antwoord` | `Das Plugin sich erneut beschreiben lassen und die Antwort behalten` |
| `Plugin.ExecArgsHelp` | `The arguments to pass to the plugin` | `De argumenten voor de plug-in` | `Die Argumente für das Plugin` |
| `Plugin.SourceHelp` | `Where the plugin comes from, such as the path of a file` | `Waar de plug-in vandaan komt, zoals het pad van een bestand` | `Woher das Plugin stammt, etwa der Pfad einer Datei` |
| `Plugin.PinHelp` | `Install this version or reference` | `Installeer deze versie of referentie` | `Diese Version oder Referenz installieren` |
| `Plugin.InstallNameHelp` | `Install it under this plugin name instead of the one the source stands for` | `Installeer onder deze plug-innaam in plaats van de naam die de bron aangeeft` | `Unter diesem Plugin-Namen installieren statt unter dem Namen, den die Quelle vorgibt` |
| `Plugin.ForceHelp` | `Replace a plugin that is already installed` | `Vervang een plug-in die al is geïnstalleerd` | `Ein bereits installiertes Plugin ersetzen` |
| `Plugin.AllHelp` | `Upgrade every installed plugin` | `Werk elke geïnstalleerde plug-in bij` | `Jedes installierte Plugin aktualisieren` |
| `Plugin.ColName` | `Name` | `Naam` | `Name` |
| `Plugin.ColVersion` | `Version` | `Versie` | `Version` |
| `Plugin.ColSource` | `Source` | `Bron` | `Quelle` |
| `Plugin.ColPath` | `Path` | `Pad` | `Pfad` |
| `Plugin.ColDescribes` | `Describes itself` | `Beschrijft zichzelf` | `Beschreibt sich` |
| `Plugin.ColNotes` | `Notes` | `Opmerkingen` | `Hinweise` |
| `Plugin.Yes` | `yes` | `ja` | `ja` |
| `Plugin.No` | `no` | `nee` | `nein` |
| `Plugin.NoneFound` | `No plugins found.` | `Geen plug-ins gevonden.` | `Keine Plugins gefunden.` |
| `Plugin.NoteShadows` | `shadows ‹1›, ‹2›` | `overschaduwt ‹1›, ‹2›` | `verdeckt ‹1›, ‹2›` |
| `Plugin.NotEnabled` | `found but not enabled: ‹1›` | `gevonden maar niet ingeschakeld: ‹1›` | `gefunden, aber nicht aktiviert: ‹1›` |
| `Plugin.Installed` | `Installed plugin '‹1›' from ‹2›` | `Plug-in '‹1›' geïnstalleerd uit ‹2›` | `Plugin '‹1›' aus ‹2› installiert` |
| `Plugin.Upgraded` | `Upgraded plugin '‹1›'` | `Plug-in '‹1›' bijgewerkt` | `Plugin '‹1›' aktualisiert` |
| `Plugin.Removed` | `Removed plugin '‹1›'` | `Plug-in '‹1›' verwijderd` | `Plugin '‹1›' entfernt` |
| `Plugin.NothingToUpgrade` | `No installed plugins to upgrade.` | `Geen geïnstalleerde plug-ins om bij te werken.` | `Keine installierten Plugins zum Aktualisieren.` |
| `Plugin.NoDescribe` | `plugin '‹1›' does not describe itself, so help and completions list it by name only` | `plug-in '‹1›' beschrijft zichzelf niet, dus help en aanvullingen tonen alleen de naam` | `Plugin '‹1›' beschreibt sich nicht, daher zeigen Hilfe und Vervollständigung nur den Namen` |
| `Plugin.ErrNoFile` | `there is no file '‹1›'` | `er is geen bestand '‹1›'` | `es gibt keine Datei '‹1›'` |
| `Plugin.ErrNoManaged` | `there is no folder for installed plugins` | `er is geen map voor geïnstalleerde plug-ins` | `es gibt keinen Ordner für installierte Plugins` |
| `Plugin.ErrNoInstaller` | `do not know how to install '‹1›'` | `weet niet hoe '‹1›' wordt geïnstalleerd` | `weiß nicht, wie '‹1›' installiert wird` |
| `Plugin.ErrNoPin` | `installing from a ‹1› cannot be pinned` | `installeren uit een ‹1› kan niet worden vastgezet` | `die Installation aus einer ‹1› kann nicht festgelegt werden` |
| `Plugin.ErrName` | `cannot make a plugin name from '‹1›' (use --name)` | `kan geen plug-innaam maken van '‹1›' (gebruik --name)` | `aus '‹1›' lässt sich kein Plugin-Name bilden (--name verwenden)` |
| `Plugin.ErrBadName` | `'‹1›' is not a valid plugin name (use a-z, 0-9, '_' and '-')` | `'‹1›' is geen geldige plug-innaam (gebruik a-z, 0-9, '_' en '-')` | `'‹1›' ist kein gültiger Plugin-Name (a-z, 0-9, '_' und '-' verwenden)` |
| `Plugin.ErrRemove` | `cannot remove '‹1›': ‹2›` | `kan '‹1›' niet verwijderen: ‹2›` | `'‹1›' kann nicht entfernt werden: ‹2›` |
| `Plugin.ErrBuiltin` | `'‹1›' is a built-in command, so a plugin of that name would never run` | `'‹1›' is een ingebouwde opdracht, dus een plug-in met die naam zou nooit draaien` | `'‹1›' ist ein eingebauter Befehl, ein Plugin dieses Namens würde nie ausgeführt` |
| `Plugin.ErrExists` | `plugin '‹1›' is already installed (replace it with --force)` | `plug-in '‹1›' is al geïnstalleerd (vervang met --force)` | `Plugin '‹1›' ist bereits installiert (mit --force ersetzen)` |
| `Plugin.ErrFetch` | `cannot install '‹1›': ‹2›` | `kan '‹1›' niet installeren: ‹2›` | `'‹1›' kann nicht installiert werden: ‹2›` |
| `Plugin.ErrIo` | `cannot change the installed plugins: ‹1›` | `kan de geïnstalleerde plug-ins niet wijzigen: ‹1›` | `die installierten Plugins lassen sich nicht ändern: ‹1›` |
| `Plugin.ErrNotFound` | `there is no plugin named '‹1›'` | `er is geen plug-in met de naam '‹1›'` | `es gibt kein Plugin namens '‹1›'` |
| `Plugin.ErrNotManaged` | `plugin '‹1›' was not installed with this command` | `plug-in '‹1›' is niet met deze opdracht geïnstalleerd` | `Plugin '‹1›' wurde nicht mit diesem Befehl installiert` |
| `Plugin.ErrNoSource` | `plugin '‹1›' has no recorded source to upgrade from` | `plug-in '‹1›' heeft geen bewaarde bron om uit bij te werken` | `für Plugin '‹1›' ist keine Quelle zum Aktualisieren gespeichert` |
| `Plugin.ErrUpgradeWhat` | `give the name of a plugin, or --all` | `geef de naam van een plug-in, of --all` | `den Namen eines Plugins angeben, oder --all` |
| `Plugin.ErrNoAnswer` | `plugin '‹1›' did not describe itself` | `plug-in '‹1›' beschreef zichzelf niet` | `Plugin '‹1›' hat sich nicht beschrieben` |

<!-- fields:end -->
