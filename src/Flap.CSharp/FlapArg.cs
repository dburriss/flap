#pragma warning disable CS8619

namespace Flap.CSharp;

/// <summary>C# twins of the F# <c>Arg</c> module: the same functions, named in PascalCase, as extension methods where the F# function takes the arg last.</summary>
public static partial class FlapArg
{
    /// <summary>
    /// `--config &lt;FILE&gt;`: the config file to read (id `config`). Global, so it works before or after a subcommand;
    /// never read from config itself; completes `.json`, `.yaml` and `.yml` files. Add it to the command and
    /// run it with `Command.parseWithConfigFiles`, which reads the file it names. With `App.envPrefix` it
    /// also reads `MYAPP_CONFIG`.
    /// </summary>
    public static global::Flap.Arg ConfigFile => global::Flap.ArgModule.configFile;

    /// <summary>
    /// `global` is reserved in F#; propagates the arg to all subcommands.
    /// </summary>
    public static global::Flap.Arg Global(this global::Flap.Arg a) =>
        global::Flap.ArgModule.Global(a);

    /// <summary>C# twin of <c>Arg.action</c>.</summary>
    public static global::Flap.Arg Action(this global::Flap.Arg a, global::Flap.ArgAction act) =>
        global::Flap.ArgModule.action(act, a);

    /// <summary>
    /// Another long name, shown in help (`-c, --colour, --color`) and offered by completions.
    /// </summary>
    public static global::Flap.Arg Alias(this global::Flap.Arg a, string l) =>
        global::Flap.ArgModule.alias(l, a);

    /// <summary>
    /// Allow the value of an option (the token right after it) or a positional to start with `-`.
    /// For a positional, a dash-leading token is accepted as its value unless it is a known flag
    /// (a trailingVarArg positional accepts known flags too).
    /// </summary>
    public static global::Flap.Arg AllowHyphenValues(this global::Flap.Arg a) =>
        global::Flap.ArgModule.allowHyphenValues(a);

    /// <summary>
    /// Option that may be repeated, collecting all values.
    /// </summary>
    public static global::Flap.Arg Append(this global::Flap.Arg a) =>
        global::Flap.ArgModule.append(a);

    /// <summary>
    /// Check one value against the arg&apos;s possible values, then its parser, then its validator.
    /// </summary>
    public static string? CheckValue(global::Flap.Arg a, string v)
    {
        var result = global::Flap.ArgModule.checkValue(a, v);
        return global::Flap.CSharp.Fs.UnitResultTo<string, string>(result, v1 => v1);
    }

    /// <summary>
    /// Check one value against the arg&apos;s possible values, then its parser, then its validator, wording a
    /// rejected possible value with `m`.
    /// </summary>
    public static string? CheckValueWith(global::Flap.Messages m, global::Flap.Arg a, string v)
    {
        var result = global::Flap.ArgModule.checkValueWith(m, a, v);
        return global::Flap.CSharp.Fs.UnitResultTo<string, string>(result, v1 => v1);
    }

    /// <summary>
    /// Complete this argument&apos;s value at runtime. The function receives the partial word being
    /// completed and returns candidates. The generated shell script calls back into the program for it.
    /// To see the args typed so far, use `completerWith`.
    /// </summary>
    public static global::Flap.Arg Completer(this global::Flap.Arg a, global::System.Func<string, global::System.Collections.Generic.IEnumerable<global::Flap.Candidate>> f) =>
        global::Flap.ArgModule.completer(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Collections.FSharpList<global::Flap.Candidate>>((v1) => global::Flap.CSharp.Fs.ListFrom<global::Flap.Candidate, global::Flap.Candidate>(f(v1), v2 => v2)), a);

    /// <summary>
    /// Like `completer`, for suggestions without descriptions.
    /// </summary>
    public static global::Flap.Arg CompleterValues(this global::Flap.Arg a, global::System.Func<string, global::System.Collections.Generic.IEnumerable<string>> f) =>
        global::Flap.ArgModule.completerValues(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Collections.FSharpList<string>>((v1) => global::Flap.CSharp.Fs.ListFrom<string, string>(f(v1), v2 => v2)), a);

    /// <summary>
    /// Like `completerWith`, for suggestions without descriptions.
    /// </summary>
    public static global::Flap.Arg CompleterValuesWith(this global::Flap.Arg a, global::System.Func<global::Flap.CompletionContext, global::System.Collections.Generic.IEnumerable<string>> f) =>
        global::Flap.ArgModule.completerValuesWith(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.CompletionContext, global::Microsoft.FSharp.Collections.FSharpList<string>>((v1) => global::Flap.CSharp.Fs.ListFrom<string, string>(f(v1), v2 => v2)), a);

    /// <summary>
    /// Complete this argument&apos;s value at runtime from a `CompletionContext`: the partially parsed `Matches` of
    /// the words before the cursor, the word being completed, the arg and the subcommand path. The result is
    /// returned as is, not filtered by the word.
    /// </summary>
    public static global::Flap.Arg CompleterWith(this global::Flap.Arg a, global::System.Func<global::Flap.CompletionContext, global::System.Collections.Generic.IEnumerable<global::Flap.Candidate>> f) =>
        global::Flap.ArgModule.completerWith(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.CompletionContext, global::Microsoft.FSharp.Collections.FSharpList<global::Flap.Candidate>>((v1) => global::Flap.CSharp.Fs.ListFrom<global::Flap.Candidate, global::Flap.Candidate>(f(v1), v2 => v2)), a);

    /// <summary>
    /// The key the arg is read from in config, relative to its command&apos;s section (`&quot;server.port&quot;` for
    /// `myapp serve` is `serve.server.port`). Without it the key is the long name, or the id. Positionals
    /// are only read from config when they have one. Keys ignore case and treat `_` and `-` alike.
    /// </summary>
    public static global::Flap.Arg ConfigKey(this global::Flap.Arg a, string key) =>
        global::Flap.ArgModule.configKey(key, a);

    /// <summary>C# twin of <c>Arg.conflictsWith</c>.</summary>
    public static global::Flap.Arg ConflictsWith(this global::Flap.Arg a, string id) =>
        global::Flap.ArgModule.conflictsWith(id, a);

    /// <summary>
    /// Flag that counts occurrences (`-vvv`).
    /// </summary>
    public static global::Flap.Arg Count(this global::Flap.Arg a) =>
        global::Flap.ArgModule.count(a);

    /// <summary>C# twin of <c>Arg.create</c>.</summary>
    public static global::Flap.Arg Create(string id) =>
        global::Flap.ArgModule.create(id);

    /// <summary>
    /// The value an option takes when given without one: `--color` = `always`, `--color=never` = `never`,
    /// absent = `defaultValue`. Allows zero values (`numArgs 0 1`). Without `requireEquals`, a
    /// following word that is not a flag is taken as the value, so `--color file` reads `file` as the value.
    /// </summary>
    public static global::Flap.Arg DefaultMissingValue(this global::Flap.Arg a, string v) =>
        global::Flap.ArgModule.defaultMissingValue(v, a);

    /// <summary>
    /// The default of the arg: `defaultValue`, else the result of `defaultWith`. It does not consider
    /// `defaultValueIf` rules.
    /// </summary>
    public static string? DefaultOf(this global::Flap.Arg a)
    {
        var result = global::Flap.ArgModule.defaultOf(a);
        return global::Flap.CSharp.Fs.OptionToRef<string, string>(result, v1 => v1);
    }

    /// <summary>
    /// A default given as a typed value, formatted once into the text the parser reads and help shows
    /// (`Arg.defaultTyped string 8080`). The text goes through the same checks as `defaultValue`, so
    /// `Command.check` reports a format that the arg&apos;s parser does not accept.
    /// </summary>
    public static global::Flap.Arg DefaultTyped<T>(this global::Flap.Arg a, global::System.Func<T, string> format, T v) =>
        global::Flap.ArgModule.defaultTyped<T>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<T, string>((v1) => format(v1)), v, a);

    /// <summary>C# twin of <c>Arg.defaultValue</c>.</summary>
    public static global::Flap.Arg DefaultValue(this global::Flap.Arg a, string v) =>
        global::Flap.ArgModule.defaultValue(v, a);

    /// <summary>
    /// When this arg is absent and arg `id` has `value` (command line or environment), take `default`
    /// instead of `defaultValue`. The first matching rule wins. The default is checked like `defaultValue`.
    /// </summary>
    public static global::Flap.Arg DefaultValueIf(this global::Flap.Arg a, string id, string value, string @default) =>
        global::Flap.ArgModule.defaultValueIf(id, value, @default, a);

    /// <summary>
    /// Like `defaultValueIf`, with the condition &quot;arg `id` is present&quot;.
    /// </summary>
    public static global::Flap.Arg DefaultValueIfPresent(this global::Flap.Arg a, string id, string @default) =>
        global::Flap.ArgModule.defaultValueIfPresent(id, @default, a);

    /// <summary>
    /// `defaultValueIf` / `defaultValueIfPresent` for several `(id, value option, default)` rules.
    /// </summary>
    public static global::Flap.Arg DefaultValueIfs(this global::Flap.Arg a, global::System.Collections.Generic.IEnumerable<(string, string?, string)> rules) =>
        global::Flap.ArgModule.defaultValueIfs(global::Flap.CSharp.Fs.ListFrom<(string, string?, string), global::System.Tuple<string, global::Microsoft.FSharp.Core.FSharpOption<string>, string>>(rules, v1 => global::System.Tuple.Create(v1.Item1, global::Flap.CSharp.Fs.OptionFromRef<string, string>(v1.Item2, v2 => v2), v1.Item3)), a);

    /// <summary>
    /// A default computed when it is needed: at parse time, and when help, docs or `Command.check` show it.
    /// It is called each time, so keep it cheap and give the same answer (`fun () -&gt; Directory.GetCurrentDirectory()`).
    /// The text is checked like `defaultValue`, and `[default: ...]` shows it. Calling something that reads the
    /// outside world makes parsing depend on it: tests can pass a function that returns a fixed value.
    /// Use either this or `defaultValue`, not both (`Command.check` reports it).
    /// </summary>
    public static global::Flap.Arg DefaultWith(this global::Flap.Arg a, global::System.Func<string> f) =>
        global::Flap.ArgModule.defaultWith(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string>(() => f()), a);

    /// <summary>C# twin of <c>Arg.delimiter</c>.</summary>
    public static global::Flap.Arg Delimiter(this global::Flap.Arg a, char c) =>
        global::Flap.ArgModule.delimiter(c, a);

    /// <summary>
    /// Still accept the arg, but warn when the command line or an environment variable uses it: `message` says
    /// why. Help marks it `[deprecated]` (add `hidden` to leave it out). The warning is in `Matches.warnings` and
    /// `Command.parse` / `run` print it to stderr.
    /// </summary>
    public static global::Flap.Arg Deprecated(this global::Flap.Arg a, string message) =>
        global::Flap.ArgModule.deprecated(message, a);

    /// <summary>
    /// Accept `--name` as another spelling of this arg, but warn when it is used. The warning names the arg&apos;s
    /// own long name as the replacement.
    /// </summary>
    public static global::Flap.Arg DeprecatedAlias(this global::Flap.Arg a, string name, string message) =>
        global::Flap.ArgModule.deprecatedAlias(name, message, a);

    /// <summary>
    /// Like `deprecated`, naming what to use instead (`--new`).
    /// </summary>
    public static global::Flap.Arg DeprecatedWith(this global::Flap.Arg a, string message, string replacement) =>
        global::Flap.ArgModule.deprecatedWith(message, replacement, a);

    /// <summary>
    /// Tell shells how to treat this arg&apos;s candidates (fixed values, paths and runtime completers).
    /// </summary>
    public static global::Flap.Arg Directive(this global::Flap.Arg a, global::Flap.Directive d) =>
        global::Flap.ArgModule.directive(d, a);

    /// <summary>
    /// Where the arg is listed in help among the args under its heading: lower numbers first, negative ones
    /// before the rest. Args with the same number keep the order they were added (or go alphabetically with
    /// `Command.sortHelp`). Default 0. Positionals are always listed by index; `-h` and `-V` stay last.
    /// </summary>
    public static global::Flap.Arg DisplayOrder(this global::Flap.Arg a, int n) =>
        global::Flap.ArgModule.displayOrder(n, a);

    /// <summary>C# twin of <c>Arg.env</c>.</summary>
    public static global::Flap.Arg Env(this global::Flap.Arg a, string name) =>
        global::Flap.ArgModule.env(name, a);

    /// <summary>
    /// The arg must be used on its own, like `--list-templates`: any other arg or a subcommand on the command
    /// line is an `ExclusiveConflict` error. Only command-line occurrences count, so environment variables and
    /// defaults of other args never conflict (they still appear in `Matches`), and global args are exempt.
    /// When it is used alone, the command&apos;s other required args, groups and `subcommandRequired` are not enforced.
    /// </summary>
    public static global::Flap.Arg Exclusive(this global::Flap.Arg a) =>
        global::Flap.ArgModule.exclusive(a);

    /// <summary>
    /// Boolean flag (no value).
    /// </summary>
    public static global::Flap.Arg Flag(this global::Flap.Arg a) =>
        global::Flap.ArgModule.flag(a);

    /// <summary>C# twin of <c>Arg.group</c>.</summary>
    public static global::Flap.Arg Group(this global::Flap.Arg a, string g) =>
        global::Flap.ArgModule.group(g, a);

    /// <summary>
    /// Whether the arg has a `defaultValue` or `defaultWith` (without calling it).
    /// </summary>
    public static bool HasDefault(this global::Flap.Arg a) =>
        global::Flap.ArgModule.hasDefault(a);

    /// <summary>C# twin of <c>Arg.help</c>.</summary>
    public static global::Flap.Arg Help(this global::Flap.Arg a, string h) =>
        global::Flap.ArgModule.help(h, a);

    /// <summary>C# twin of <c>Arg.helpHeading</c>.</summary>
    public static global::Flap.Arg HelpHeading(this global::Flap.Arg a, string h) =>
        global::Flap.ArgModule.helpHeading(h, a);

    /// <summary>
    /// Hide from `-h`, `--help` and shell completions.
    /// </summary>
    public static global::Flap.Arg Hidden(this global::Flap.Arg a) =>
        global::Flap.ArgModule.hidden(a);

    /// <summary>
    /// Another long name that is accepted but left out of help, docs and completions (clap&apos;s `alias`).
    /// </summary>
    public static global::Flap.Arg HiddenAlias(this global::Flap.Arg a, string l) =>
        global::Flap.ArgModule.hiddenAlias(l, a);

    /// <summary>
    /// Whether the arg is left out of both `-h` and `--help`: it is also left out of shell completions and the
    /// `[OPTIONS]` marker of the usage line.
    /// </summary>
    public static bool HiddenEverywhere(this global::Flap.Arg a) =>
        global::Flap.ArgModule.hiddenEverywhere(a);

    /// <summary>
    /// Whether the arg is left out of the help for `-h` (`long` = false) or `--help` (`long` = true).
    /// </summary>
    public static bool HiddenIn(this global::Flap.Arg a, bool @long) =>
        global::Flap.ArgModule.hiddenIn(@long, a);

    /// <summary>
    /// Leave `[config: ..]` out of this arg&apos;s help (see `Command.showConfigKeys`).
    /// </summary>
    public static global::Flap.Arg HideConfigKey(this global::Flap.Arg a) =>
        global::Flap.ArgModule.hideConfigKey(a);

    /// <summary>
    /// Leave `[default: ..]` out of help.
    /// </summary>
    public static global::Flap.Arg HideDefaultValue(this global::Flap.Arg a) =>
        global::Flap.ArgModule.hideDefaultValue(a);

    /// <summary>
    /// Leave `[env: ..]` out of help.
    /// </summary>
    public static global::Flap.Arg HideEnv(this global::Flap.Arg a) =>
        global::Flap.ArgModule.hideEnv(a);

    /// <summary>
    /// Leave the arg out of `--help` but keep it in `-h`. It still parses and still completes.
    /// </summary>
    public static global::Flap.Arg HideLongHelp(this global::Flap.Arg a) =>
        global::Flap.ArgModule.hideLongHelp(a);

    /// <summary>
    /// Leave `[possible values: ..]` out of help (and the `Possible values:` list of `--help`).
    /// </summary>
    public static global::Flap.Arg HidePossibleValues(this global::Flap.Arg a) =>
        global::Flap.ArgModule.hidePossibleValues(a);

    /// <summary>
    /// Leave the arg out of `-h` but keep it in `--help`: for advanced options a short summary can skip.
    /// It still parses and still completes. Combined with `hideLongHelp` it is the same as `hidden`.
    /// </summary>
    public static global::Flap.Arg HideShortHelp(this global::Flap.Arg a) =>
        global::Flap.ArgModule.hideShortHelp(a);

    /// <summary>
    /// Match possible values (names and aliases) regardless of case. The value stored in `Matches` is
    /// still the name as declared, whatever the user typed.
    /// </summary>
    public static global::Flap.Arg IgnoreCase(this global::Flap.Arg a) =>
        global::Flap.ArgModule.ignoreCase(a);

    /// <summary>C# twin of <c>Arg.isPositional</c>.</summary>
    public static bool IsPositional(this global::Flap.Arg a) =>
        global::Flap.ArgModule.isPositional(a);

    /// <summary>
    /// Keep candidates in the given order (Bash 4.4+, Zsh, Fish, Nushell; PowerShell always does).
    /// </summary>
    public static global::Flap.Arg KeepOrder(this global::Flap.Arg a) =>
        global::Flap.ArgModule.keepOrder(a);

    /// <summary>C# twin of <c>Arg.long</c>.</summary>
    public static global::Flap.Arg Long(this global::Flap.Arg a, string l) =>
        global::Flap.ArgModule.@long(l, a);

    /// <summary>
    /// Longer help shown by `--help` only; `-h` and shell completions show `help`. Separate paragraphs with a
    /// blank line. Without `help`, `-h` and completions show the first paragraph of this. Without `longHelp`,
    /// `--help` shows `help`. When any arg has long help, `--help` lists its args one per block, the
    /// description below the name with a blank line between args, like clap.
    /// </summary>
    public static global::Flap.Arg LongHelp(this global::Flap.Arg a, string h) =>
        global::Flap.ArgModule.longHelp(h, a);

    /// <summary>
    /// Every long name the parser accepts: the long name, then the visible and hidden aliases.
    /// </summary>
    public static global::System.Collections.Generic.IReadOnlyList<string> LongNames(this global::Flap.Arg a)
    {
        var result = global::Flap.ArgModule.longNames(a);
        return global::Flap.CSharp.Fs.ListTo<string, string>(result, v1 => v1);
    }

    /// <summary>
    /// Positional/option taking any number of values.
    /// </summary>
    public static global::Flap.Arg ManyValues(this global::Flap.Arg a) =>
        global::Flap.ArgModule.manyValues(a);

    /// <summary>
    /// Let a boolean flag with a long name also be turned off with `--no-&lt;long&gt;` (and `--no-&lt;alias&gt;`).
    /// `--color --no-color` and `--no-color --color` are not errors: the last one given wins, and either
    /// beats the arg&apos;s environment variable. A negated flag counts as not given for `requires`,
    /// `conflictsWith` and groups (but still satisfies `required`). Help shows `--[no-]color`.
    /// </summary>
    public static global::Flap.Arg Negatable(this global::Flap.Arg a) =>
        global::Flap.ArgModule.negatable(a);

    /// <summary>
    /// Never read this arg from config (for `--config` itself, or args that must be typed each time).
    /// </summary>
    public static global::Flap.Arg NoConfig(this global::Flap.Arg a) =>
        global::Flap.ArgModule.noConfig(a);

    /// <summary>
    /// The arg gets no automatic environment variable from `App.envPrefix`. An explicit `Arg.env` still works.
    /// </summary>
    public static global::Flap.Arg NoEnv(this global::Flap.Arg a) =>
        global::Flap.ArgModule.noEnv(a);

    /// <summary>
    /// Don&apos;t fall back to file names when there are no candidates (Bash; Zsh, Fish and PowerShell never do).
    /// </summary>
    public static global::Flap.Arg NoFileFallback(this global::Flap.Arg a) =>
        global::Flap.ArgModule.noFileFallback(a);

    /// <summary>
    /// Don&apos;t add a space after a completed value (Bash, Zsh).
    /// </summary>
    public static global::Flap.Arg NoSpace(this global::Flap.Arg a) =>
        global::Flap.ArgModule.noSpace(a);

    /// <summary>
    /// Accept between `min` and `max` values (for options this is per occurrence, for positionals total).
    /// </summary>
    public static global::Flap.Arg NumArgs(this global::Flap.Arg a, int min, int max) =>
        global::Flap.ArgModule.numArgs(min, max, a);

    /// <summary>
    /// When this arg is given, remove `id` (an arg or group id) as if it was not: the later one wins
    /// instead of causing a conflict or both being set. Give an arg its own id to keep only the last
    /// occurrence of an `append` option. An overridden arg&apos;s environment variable is ignored too.
    /// </summary>
    public static global::Flap.Arg OverridesWith(this global::Flap.Arg a, string id) =>
        global::Flap.ArgModule.overridesWith(id, a);

    /// <summary>
    /// Check each value with a typed parser (e.g. `Value.int`) during parsing. A value that does not
    /// convert is a usage error (`InvalidValue`, exit code 2), like a value outside `possibleValues`.
    /// Runs before `validate`. Values are still stored as strings; use `Arg.typed` for typed access.
    /// </summary>
    public static global::Flap.Arg Parser<T>(this global::Flap.Arg a, global::System.Func<string, global::Flap.CSharp.Result<T, string>> p) =>
        global::Flap.ArgModule.parser<T>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => global::Flap.CSharp.Fs.ResultFrom<T, string, T, string>(p(v1), v2 => v2, v3 => v3)), a);

    /// <summary>
    /// Like `parser`, for a `ValueParser`: also sets its value name and completion hint, unless the arg
    /// already has its own. Put `valueName` / `valueHint` before it, or after it to override.
    /// </summary>
    public static global::Flap.Arg ParserWith<T>(this global::Flap.Arg a, global::Flap.ValueParser<T> p) =>
        global::Flap.ArgModule.parserWith<T>(p, a);

    /// <summary>
    /// Positional argument at 1-based index.
    /// </summary>
    public static global::Flap.Arg Positional(this global::Flap.Arg a, int index) =>
        global::Flap.ArgModule.positional(index, a);

    /// <summary>
    /// Add one possible value, which can have a description, aliases or be hidden (see `PossibleValue`).
    /// </summary>
    public static global::Flap.Arg PossibleValue(this global::Flap.Arg a, global::Flap.PossibleValue pv) =>
        global::Flap.ArgModule.possibleValue(pv, a);

    /// <summary>
    /// Restrict the arg to these values. Shortcut for `possibleValuesWith` with a plain `PossibleValue.create`
    /// for each name. Replaces any possible values set before.
    /// </summary>
    public static global::Flap.Arg PossibleValues(this global::Flap.Arg a, global::System.Collections.Generic.IEnumerable<string> vs) =>
        global::Flap.ArgModule.possibleValues(global::Flap.CSharp.Fs.ListFrom<string, string>(vs, v1 => v1), a);

    /// <summary>
    /// Restrict the arg to these values. Replaces any possible values set before.
    /// </summary>
    public static global::Flap.Arg PossibleValuesWith(this global::Flap.Arg a, global::System.Collections.Generic.IEnumerable<global::Flap.PossibleValue> pvs) =>
        global::Flap.ArgModule.possibleValuesWith(global::Flap.CSharp.Fs.ListFrom<global::Flap.PossibleValue, global::Flap.PossibleValue>(pvs, v1 => v1), a);

    /// <summary>
    /// Mark the arg as one whose value can be `-`, meaning standard input, for a parser of your own (the built-in
    /// `Value.Described.fileOrStdin` does it for you). `Command.check` reports a command where two args do.
    /// </summary>
    public static global::Flap.Arg ReadsStdin(this global::Flap.Arg a) =>
        global::Flap.ArgModule.readsStdin(a);

    /// <summary>
    /// The option takes its value only as `--opt=value` or `-o=value`. `--opt value` is a usage error with a
    /// tip, and `--opt` alone uses `defaultMissingValue` if there is one. Avoids the ambiguity of an optional value.
    /// </summary>
    public static global::Flap.Arg RequireEquals(this global::Flap.Arg a) =>
        global::Flap.ArgModule.requireEquals(a);

    /// <summary>C# twin of <c>Arg.required</c>.</summary>
    public static global::Flap.Arg Required(this global::Flap.Arg a) =>
        global::Flap.ArgModule.required(a);

    /// <summary>
    /// Required when arg `id` has `value` (given on the command line or by its environment variable; a default
    /// does not count). Repeated calls are alternatives: any one of them makes this arg required. The value is
    /// matched like the other arg&apos;s possible values, so an alias or a different case (`ignoreCase`) works.
    /// </summary>
    public static global::Flap.Arg RequiredIfEq(this global::Flap.Arg a, string id, string value) =>
        global::Flap.ArgModule.requiredIfEq(id, value, a);

    /// <summary>
    /// Required when all of these `(id, value)` pairs match.
    /// </summary>
    public static global::Flap.Arg RequiredIfEqAll(this global::Flap.Arg a, global::System.Collections.Generic.IEnumerable<(string, string)> pairs) =>
        global::Flap.ArgModule.requiredIfEqAll(global::Flap.CSharp.Fs.ListFrom<(string, string), global::System.Tuple<string, string>>(pairs, v1 => global::System.Tuple.Create(v1.Item1, v1.Item2)), a);

    /// <summary>
    /// Required when any of these `(id, value)` pairs matches. Same as one `requiredIfEq` per pair.
    /// </summary>
    public static global::Flap.Arg RequiredIfEqAny(this global::Flap.Arg a, global::System.Collections.Generic.IEnumerable<(string, string)> pairs) =>
        global::Flap.ArgModule.requiredIfEqAny(global::Flap.CSharp.Fs.ListFrom<(string, string), global::System.Tuple<string, string>>(pairs, v1 => global::System.Tuple.Create(v1.Item1, v1.Item2)), a);

    /// <summary>C# twin of <c>Arg.requiredUnless</c>.</summary>
    public static global::Flap.Arg RequiredUnless(this global::Flap.Arg a, string id) =>
        global::Flap.ArgModule.requiredUnless(id, a);

    /// <summary>
    /// Required unless all of these args (or groups) are present. `requiredUnless` is the &quot;any&quot; form:
    /// required unless at least one is present.
    /// </summary>
    public static global::Flap.Arg RequiredUnlessAll(this global::Flap.Arg a, global::System.Collections.Generic.IEnumerable<string> ids) =>
        global::Flap.ArgModule.requiredUnlessAll(global::Flap.CSharp.Fs.ListFrom<string, string>(ids, v1 => v1), a);

    /// <summary>C# twin of <c>Arg.requires</c>.</summary>
    public static global::Flap.Arg Requires(this global::Flap.Arg a, string id) =>
        global::Flap.ArgModule.requires(id, a);

    /// <summary>
    /// When this arg has `value`, arg or group `id` must be present too (`requires` without the condition).
    /// </summary>
    public static global::Flap.Arg RequiresIf(this global::Flap.Arg a, string value, string id) =>
        global::Flap.ArgModule.requiresIf(value, id, a);

    /// <summary>
    /// `requiresIf` for several `(value, id)` pairs.
    /// </summary>
    public static global::Flap.Arg RequiresIfs(this global::Flap.Arg a, global::System.Collections.Generic.IEnumerable<(string, string)> pairs) =>
        global::Flap.ArgModule.requiresIfs(global::Flap.CSharp.Fs.ListFrom<(string, string), global::System.Tuple<string, string>>(pairs, v1 => global::System.Tuple.Create(v1.Item1, v1.Item2)), a);

    /// <summary>
    /// `resolveValueWith` with the English messages.
    /// </summary>
    public static global::Flap.CSharp.Result<string, string> ResolveValue(global::Flap.Arg a, string v)
    {
        var result = global::Flap.ArgModule.resolveValue(a, v);
        return global::Flap.CSharp.Fs.ResultTo<string, string, string, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// Check one value against the arg&apos;s possible values, then its parser, then its validator, and return
    /// the value to store: the canonical name when it matched a possible value or alias, else `v`. The
    /// parser and validator see the canonical value.
    /// </summary>
    public static global::Flap.CSharp.Result<string, string> ResolveValueWith(global::Flap.Messages m, global::Flap.Arg a, string v)
    {
        var result = global::Flap.ArgModule.resolveValueWith(m, a, v);
        return global::Flap.CSharp.Fs.ResultTo<string, string, string, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>C# twin of <c>Arg.short</c>.</summary>
    public static global::Flap.Arg Short(this global::Flap.Arg a, char c) =>
        global::Flap.ArgModule.@short(c, a);

    /// <summary>
    /// Another short name, accepted but left out of help, docs and completions (clap&apos;s `short_alias`).
    /// </summary>
    public static global::Flap.Arg ShortAlias(this global::Flap.Arg a, char c) =>
        global::Flap.ArgModule.shortAlias(c, a);

    /// <summary>
    /// Every short name the parser accepts: the short name, then the visible and hidden short aliases.
    /// </summary>
    public static global::System.Collections.Generic.IReadOnlyList<char> ShortNames(this global::Flap.Arg a)
    {
        var result = global::Flap.ArgModule.shortNames(a);
        return global::Flap.CSharp.Fs.ListTo<char, char>(result, v1 => v1);
    }

    /// <summary>C# twin of <c>Arg.takesValue</c>.</summary>
    public static bool TakesValue(this global::Flap.Arg a) =>
        global::Flap.ArgModule.takesValue(a);

    /// <summary>
    /// Last positional: after its first value, every remaining token is taken verbatim (no flag,
    /// subcommand, help or version handling). Implies multi-value: if the arg is not already
    /// multi-value (MaxValues &gt; 1) it becomes Append with 1..Int32.MaxValue values.
    /// </summary>
    public static global::Flap.Arg TrailingVarArg(this global::Flap.Arg a) =>
        global::Flap.ArgModule.trailingVarArg(a);

    /// <summary>
    /// Finish the arg as a typed handle: sets `parser p` and returns an `ArgKey&lt;&apos;T&gt;` for
    /// `Command.argKey` and `Matches.get`. Put it last in the pipeline.
    /// </summary>
    public static global::Flap.ArgKey<T> Typed<T>(this global::Flap.Arg a, global::System.Func<string, global::Flap.CSharp.Result<T, string>> p) =>
        global::Flap.ArgModule.typed<T>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => global::Flap.CSharp.Fs.ResultFrom<T, string, T, string>(p(v1), v2 => v2, v3 => v3)), a);

    /// <summary>
    /// Like `typed`, for a `ValueParser`; see `parserWith`.
    /// </summary>
    public static global::Flap.ArgKey<T> TypedWith<T>(this global::Flap.Arg a, global::Flap.ValueParser<T> p) =>
        global::Flap.ArgModule.typedWith<T>(p, a);

    /// <summary>C# twin of <c>Arg.validate</c>.</summary>
    public static global::Flap.Arg Validate(this global::Flap.Arg a, global::System.Func<string, string?> f) =>
        global::Flap.ArgModule.validate(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<global::Microsoft.FSharp.Core.Unit, string>>((v1) => global::Flap.CSharp.Fs.UnitResultFrom<string, string>(f(v1), v2 => v2)), a);

    /// <summary>
    /// Hint the kind of value (e.g. `FilePath`, `DirPath`) so shell completions can complete paths.
    /// </summary>
    public static global::Flap.Arg ValueHint(this global::Flap.Arg a, global::Flap.ValueHint h) =>
        global::Flap.ArgModule.valueHint(h, a);

    /// <summary>C# twin of <c>Arg.valueName</c>.</summary>
    public static global::Flap.Arg ValueName(this global::Flap.Arg a, string n) =>
        global::Flap.ArgModule.valueName(n, a);

    /// <summary>
    /// Another short name, shown in help (`-c, -k, --colour`) and offered by completions
    /// (clap&apos;s `visible_short_alias`).
    /// </summary>
    public static global::Flap.Arg VisibleShortAlias(this global::Flap.Arg a, char c) =>
        global::Flap.ArgModule.visibleShortAlias(c, a);

}
