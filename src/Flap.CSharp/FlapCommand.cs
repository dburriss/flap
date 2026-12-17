#pragma warning disable CS8619

namespace Flap.CSharp;

/// <summary>C# twins of the F# <c>Command</c> module: the same functions, named in PascalCase, as extension methods where the F# function takes the command last.</summary>
public static partial class FlapCommand
{
    /// <summary>C# twin of <c>Command.about</c>.</summary>
    public static global::Flap.Command About(this global::Flap.Command c, string a) =>
        global::Flap.CommandModule.about(a, c);

    /// <summary>
    /// Run `f ctx code` after the handler of this command and of every subcommand below it, with the exit code
    /// so far; it returns the final exit code. It does not run when a `before` hook or middleware stopped the run
    /// earlier in the chain, or when something threw.
    /// </summary>
    public static global::Flap.Command After(this global::Flap.Command c, global::System.Func<global::Flap.Context, int, int> f) =>
        global::Flap.CommandModule.after(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.Context, int, int>((v1, v2) => f(v1, v2)), c);

    /// <summary>C# twin of <c>Command.afterHelp</c>.</summary>
    public static global::Flap.Command AfterHelp(this global::Flap.Command c, string a) =>
        global::Flap.CommandModule.afterHelp(a, c);

    /// <summary>
    /// Another name for the subcommand, shown in help and offered by completions.
    /// </summary>
    public static global::Flap.Command Alias(this global::Flap.Command c, string a) =>
        global::Flap.CommandModule.alias(a, c);

    /// <summary>C# twin of <c>Command.allowExternalSubcommands</c>.</summary>
    public static global::Flap.Command AllowExternalSubcommands(this global::Flap.Command c) =>
        global::Flap.CommandModule.allowExternalSubcommands(c);

    /// <summary>C# twin of <c>Command.arg</c>.</summary>
    public static global::Flap.Command Arg(this global::Flap.Command c, global::Flap.Arg a) =>
        global::Flap.CommandModule.arg(a, c);

    /// <summary>
    /// Add the argument behind a typed handle (see `Arg.typed`).
    /// </summary>
    public static global::Flap.Command ArgKey<T>(this global::Flap.Command c, global::Flap.ArgKey<T> k) =>
        global::Flap.CommandModule.argKey<T>(k, c);

    /// <summary>C# twin of <c>Command.argRequiredElseHelp</c>.</summary>
    public static global::Flap.Command ArgRequiredElseHelp(this global::Flap.Command c) =>
        global::Flap.CommandModule.argRequiredElseHelp(c);

    /// <summary>C# twin of <c>Command.args</c>.</summary>
    public static global::Flap.Command Args(this global::Flap.Command c, global::System.Collections.Generic.IEnumerable<global::Flap.Arg> xs) =>
        global::Flap.CommandModule.args(global::Flap.CSharp.Fs.ListFrom<global::Flap.Arg, global::Flap.Arg>(xs, v1 => v1), c);

    /// <summary>
    /// Args of this command (not globals, not environment or default values) cannot be typed together with a
    /// subcommand: `app --verbose sub` is an `ArgumentConflict` of `--verbose` and `sub` (clap&apos;s
    /// `args_conflicts_with_subcommands`). Without it they are accepted. `Command.check` rejects it on a command
    /// without subcommands or args, with a default subcommand, and with required args unless
    /// `subcommandNegatesRequired` is set. Off by default.
    /// </summary>
    public static global::Flap.Command ArgsConflictWithSubcommands(this global::Flap.Command c) =>
        global::Flap.CommandModule.argsConflictWithSubcommands(c);

    /// <summary>C# twin of <c>Command.author</c>.</summary>
    public static global::Flap.Command Author(this global::Flap.Command c, string a) =>
        global::Flap.CommandModule.author(a, c);

    /// <summary>
    /// Run `f` before the handler of this command and of every subcommand below it (set up logging from `-v`, check
    /// a login). `Error e` stops the run: it is printed like a handler error and the exit code is `e.Code`. Works
    /// with sync and async handlers without blocking.
    /// </summary>
    public static global::Flap.Command Before(this global::Flap.Command c, global::System.Func<global::Flap.Context, global::Flap.HandlerError?> f) =>
        global::Flap.CommandModule.before(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.Context, global::Microsoft.FSharp.Core.FSharpResult<global::Microsoft.FSharp.Core.Unit, global::Flap.HandlerError>>((v1) => global::Flap.CSharp.Fs.UnitResultFrom<global::Flap.HandlerError, global::Flap.HandlerError>(f(v1), v2 => v2)), c);

    /// <summary>C# twin of <c>Command.beforeHelp</c>.</summary>
    public static global::Flap.Command BeforeHelp(this global::Flap.Command c, string a) =>
        global::Flap.CommandModule.beforeHelp(a, c);

    /// <summary>
    /// Validate a command definition. Returns a list of problems (empty when OK). `App.check` also checks the
    /// settings of a program.
    /// </summary>
    public static global::System.Collections.Generic.IReadOnlyList<string> Check(this global::Flap.Command c)
    {
        var result = global::Flap.CommandModule.check(c);
        return global::Flap.CSharp.Fs.ListTo<string, string>(result, v1 => v1);
    }

    /// <summary>C# twin of <c>Command.create</c>.</summary>
    public static global::Flap.Command Create(string name) =>
        global::Flap.CommandModule.create(name);

    /// <summary>
    /// Throw if the definition is invalid (use in tests / at startup, like clap&apos;s debug_assert).
    /// </summary>
    public static global::Flap.Command DebugAssert(this global::Flap.Command c) =>
        global::Flap.CommandModule.debugAssert(c);

    /// <summary>
    /// Run the subcommand `name` when none is given: `app` and `app --port 80` behave as `app serve` and
    /// `app serve --port 80` (commander&apos;s `isDefault`, Spectre&apos;s `SetDefaultCommand`). The root&apos;s own options are
    /// still read at the root; the first option or positional it does not know starts the default command&apos;s
    /// arguments, so the default&apos;s flags work at the root. A positional the root declares wins, and a word that
    /// names another subcommand always selects it. A stray word that is not a flag still reports an unknown
    /// subcommand (with a suggestion) when the default takes no positional arguments. Help marks it `(default)`
    /// and lists its options under the root&apos;s. `Command.check` rejects a name that is not a subcommand,
    /// `subcommandRequired`, `argRequiredElseHelp`, `allowExternalSubcommands`, and a default arg that reuses a
    /// root arg&apos;s flag.
    /// </summary>
    public static global::Flap.Command DefaultSubcommand(this global::Flap.Command c, string name) =>
        global::Flap.CommandModule.defaultSubcommand(name, c);

    /// <summary>
    /// Still accept the subcommand, but warn when it is named: `message` says why. Help marks it `[deprecated]`
    /// (add `hidden` to leave it out). The warning is in `Matches.warnings` and `Command.parse` / `run` print it.
    /// </summary>
    public static global::Flap.Command Deprecated(this global::Flap.Command c, string message) =>
        global::Flap.CommandModule.deprecated(message, c);

    /// <summary>
    /// Accept `name` as another name of this subcommand, but warn when it is used (the subcommand&apos;s own name is
    /// the replacement).
    /// </summary>
    public static global::Flap.Command DeprecatedAlias(this global::Flap.Command c, string name, string message) =>
        global::Flap.CommandModule.deprecatedAlias(name, message, c);

    /// <summary>
    /// Like `deprecated`, naming the subcommand to use instead.
    /// </summary>
    public static global::Flap.Command DeprecatedWith(this global::Flap.Command c, string message, string replacement) =>
        global::Flap.CommandModule.deprecatedWith(message, replacement, c);

    /// <summary>C# twin of <c>Command.disableHelpFlag</c>.</summary>
    public static global::Flap.Command DisableHelpFlag(this global::Flap.Command c) =>
        global::Flap.CommandModule.disableHelpFlag(c);

    /// <summary>
    /// Leave out the built-in `help` subcommand of this command: `app help x` is no longer help, and `help` is not
    /// listed under Commands (`-h` and `--help` stay). A subcommand you name `help` is unaffected. Off by default.
    /// </summary>
    public static global::Flap.Command DisableHelpSubcommand(this global::Flap.Command c) =>
        global::Flap.CommandModule.disableHelpSubcommand(c);

    /// <summary>C# twin of <c>Command.disableVersionFlag</c>.</summary>
    public static global::Flap.Command DisableVersionFlag(this global::Flap.Command c) =>
        global::Flap.CommandModule.disableVersionFlag(c);

    /// <summary>
    /// Where this subcommand is listed in its parent&apos;s help among the commands under its heading: lower numbers
    /// first. Commands with the same number keep the order they were added (or go alphabetically with
    /// `Command.sortHelp`). Default 0. Help only; it does not affect parsing or completions.
    /// </summary>
    public static global::Flap.Command DisplayOrder(this global::Flap.Command c, int n) =>
        global::Flap.CommandModule.displayOrder(n, c);

    /// <summary>
    /// An error raised by the app in the parser&apos;s style: `error: &lt;msg&gt;`, then the usage line of `cmd` (as a
    /// root command), worded in English. The usage line is drawn when the error is rendered, in the theme of the
    /// stream. Add a tip with `ParseError.withTip`; `ParseError.exitCode` is 2. Use `App.error` to word the usage
    /// line with the app&apos;s own messages.
    /// </summary>
    public static global::Flap.ParseError Error(global::Flap.Command cmd, string msg) =>
        global::Flap.CommandModule.error(cmd, msg);

    /// <summary>
    /// Like `error`, for a subcommand: `path` is the subcommand names from `root` (`[&quot;remote&quot;; &quot;add&quot;]`). The usage
    /// shows the full path and the inherited global args. An unknown name is a `DefinitionError`.
    /// </summary>
    public static global::Flap.ParseError ErrorAt(global::System.Collections.Generic.IEnumerable<string> path, global::Flap.Command root, string msg) =>
        global::Flap.CommandModule.errorAt(global::Flap.CSharp.Fs.ListFrom<string, string>(path, v1 => v1), root, msg);

    /// <summary>
    /// Add an example to the `Examples:` section of `--help` (not `-h`), printed after the options and before
    /// the after-help text: `example &quot;app build --release&quot; &quot;Build for release&quot;`. The description may be empty.
    /// </summary>
    public static global::Flap.Command Example(this global::Flap.Command c, string commandLine, string description) =>
        global::Flap.CommandModule.example(commandLine, description, c);

    /// <summary>
    /// Declare a group. Members are arg ids.
    /// </summary>
    public static global::Flap.Command Group(this global::Flap.Command c, string id, global::System.Collections.Generic.IEnumerable<string> members, bool required, bool multiple) =>
        global::Flap.CommandModule.group(id, global::Flap.CSharp.Fs.ListFrom<string, string>(members, v1 => v1), required, multiple, c);

    /// <summary>
    /// Run `f` when this is the deepest command matched by `Command.run`; its result is the exit code. Parsing
    /// ignores handlers, so `Command.tryParse` and `Command.parse` behave as before. With `allowExternalSubcommands`
    /// the handler also receives the external subcommand (`Context.External`).
    /// </summary>
    public static global::Flap.Command Handler(this global::Flap.Command c, global::System.Func<global::Flap.Context, int> f) =>
        global::Flap.CommandModule.handler(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.Context, int>((v1) => f(v1)), c);

    /// <summary>
    /// Like `handler`, but it can fail: `Error e` prints `error: ...` (and `tip: ...`) to stderr in the theme and
    /// exits with `e.Code` (1 unless set with `HandlerError.withCode`). No usage is shown: it is not a usage error.
    /// </summary>
    public static global::Flap.Command HandlerResult(this global::Flap.Command c, global::System.Func<global::Flap.Context, global::Flap.CSharp.Result<int, global::Flap.HandlerError>> f) =>
        global::Flap.CommandModule.handlerResult(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.Context, global::Microsoft.FSharp.Core.FSharpResult<int, global::Flap.HandlerError>>((v1) => global::Flap.CSharp.Fs.ResultFrom<int, global::Flap.HandlerError, int, global::Flap.HandlerError>(f(v1), v2 => v2, v3 => v3)), c);

    /// <summary>
    /// A handler returning `Task&lt;int&gt;`; see `handlerTaskResult`.
    /// </summary>
    public static global::Flap.Command HandlerTask(this global::Flap.Command c, global::System.Func<global::Flap.Context, global::System.Threading.Tasks.Task<int>> f) =>
        global::Flap.CommandModule.handlerTask(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.Context, global::System.Threading.Tasks.Task<int>>((v1) => f(v1)), c);

    /// <summary>
    /// Like `handlerResult`, but it returns a `Task`. `ctx.Cancel` is cancelled by the first Ctrl+C under
    /// `Command.runTask`, `runAsync` or `run`; pass it on to whatever you await. If the task ends with
    /// `OperationCanceledException` the exit code is 130. Under Fable `Task` is a JavaScript promise.
    /// </summary>
    public static global::Flap.Command HandlerTaskResult(this global::Flap.Command c, global::System.Func<global::Flap.Context, global::System.Threading.Tasks.Task<global::Flap.CSharp.Result<int, global::Flap.HandlerError>>> f) =>
        global::Flap.CommandModule.handlerTaskResult(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.Context, global::System.Threading.Tasks.Task<global::Microsoft.FSharp.Core.FSharpResult<int, global::Flap.HandlerError>>>((v1) => global::Flap.CSharp.Fs.TaskMap<global::Flap.CSharp.Result<int, global::Flap.HandlerError>, global::Microsoft.FSharp.Core.FSharpResult<int, global::Flap.HandlerError>>(f(v1), v2 => global::Flap.CSharp.Fs.ResultFrom<int, global::Flap.HandlerError, int, global::Flap.HandlerError>(v2, v3 => v3, v4 => v4))), c);

    /// <summary>
    /// List this command under a custom heading in its parent&apos;s help instead of `Commands:`.
    /// Affects help output only; parsing and shell completion are unchanged.
    /// </summary>
    public static global::Flap.Command HelpHeading(this global::Flap.Command c, string h) =>
        global::Flap.CommandModule.helpHeading(h, c);

    /// <summary>C# twin of <c>Command.hidden</c>.</summary>
    public static global::Flap.Command Hidden(this global::Flap.Command c) =>
        global::Flap.CommandModule.hidden(c);

    /// <summary>
    /// Another name that is accepted but left out of help, docs and completions (clap&apos;s `alias`).
    /// </summary>
    public static global::Flap.Command HiddenAlias(this global::Flap.Command c, string a) =>
        global::Flap.CommandModule.hiddenAlias(a, c);

    /// <summary>
    /// Accept a long option shortened to any unambiguous prefix (clap&apos;s `infer_long_args`): `--verb` for `--verbose`,
    /// `--no-col` for `--no-colour`. The whole name always wins (`--out` stays `--out` when `--output` exists), and
    /// aliases count, so `--col` matches `--colour` and its alias `--color` as one option. A prefix that fits
    /// several options is an `AmbiguousArgument` error listing them. A command&apos;s own setting: subcommands do not
    /// inherit it. Off by default.
    /// </summary>
    public static global::Flap.Command InferLongArgs(this global::Flap.Command c) =>
        global::Flap.CommandModule.inferLongArgs(c);

    /// <summary>
    /// Accept a subcommand named by any unambiguous prefix (clap&apos;s `infer_subcommands`, cobra&apos;s
    /// `EnablePrefixMatching`): `app ins` for `install`, also `app help ins`. The whole name or alias always wins,
    /// the name and aliases of one subcommand are not ambiguous with each other, and a prefix that fits several
    /// subcommands is an `AmbiguousSubcommand` error listing them. Hidden subcommands are only reached by their
    /// whole name, and a word is only read as a prefix once the command&apos;s positionals are filled. The built-in
    /// `help` subcommand is not abbreviated. A command&apos;s own setting, off by default. `Command.check` rejects it
    /// together with `allowExternalSubcommands`.
    /// </summary>
    public static global::Flap.Command InferSubcommands(this global::Flap.Command c) =>
        global::Flap.CommandModule.inferSubcommands(c);

    /// <summary>C# twin of <c>Command.longAbout</c>.</summary>
    public static global::Flap.Command LongAbout(this global::Flap.Command c, string a) =>
        global::Flap.CommandModule.longAbout(a, c);

    /// <summary>
    /// A longer version text for `--version`, after the command name: `--version` prints
    /// `app 1.2.3 (build 4f2c1a, 2026-12-04)` while `-V` prints `app 1.2.3`. Without `version`, `-V` shows it too.
    /// </summary>
    public static global::Flap.Command LongVersion(this global::Flap.Command c, string v) =>
        global::Flap.CommandModule.longVersion(v, c);

    /// <summary>
    /// Wrap the handler of this command **and of every subcommand below it** (cobra&apos;s `PersistentPreRun`, as one
    /// function): `f ctx next` may do things before, call `next ctx` to run what is inside, do things after (a
    /// `try/finally`, a stopwatch, a `use`), change the exit code it returns, or skip `next` to stop the run
    /// with its own code. The root&apos;s middleware is outermost, then each subcommand&apos;s, then the handler; the first
    /// one added to a command is outside the next. It runs only when a handler is about to run, not for help,
    /// version, completion or usage errors. A handler&apos;s `Error` is printed before it reaches the middleware as an
    /// exit code. Around a `Task` or `Async` handler on .NET a sync middleware blocks a thread while `next` runs;
    /// use `middlewareTask` / `middlewareAsync` (or `before` / `after`) to avoid it, and under Fable.
    /// </summary>
    public static global::Flap.Command Middleware(this global::Flap.Command c, global::System.Func<global::Flap.Context, global::System.Func<global::Flap.Context, int>, int> f) =>
        global::Flap.CommandModule.middleware(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.Context, global::Microsoft.FSharp.Core.FSharpFunc<global::Flap.Context, int>, int>((v1, v2) => f(v1, ((v3) => v2.Invoke(v3)))), c);

    /// <summary>
    /// Like `middleware`, but only for this command&apos;s own handler, not for its subcommands (cobra&apos;s `PreRun`).
    /// </summary>
    public static global::Flap.Command MiddlewareHere(this global::Flap.Command c, global::System.Func<global::Flap.Context, global::System.Func<global::Flap.Context, int>, int> f) =>
        global::Flap.CommandModule.middlewareHere(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.Context, global::Microsoft.FSharp.Core.FSharpFunc<global::Flap.Context, int>, int>((v1, v2) => f(v1, ((v3) => v2.Invoke(v3)))), c);

    /// <summary>
    /// `middleware` with `Task` in place of `int`.
    /// </summary>
    public static global::Flap.Command MiddlewareTask(this global::Flap.Command c, global::System.Func<global::Flap.Context, global::System.Func<global::Flap.Context, global::System.Threading.Tasks.Task<int>>, global::System.Threading.Tasks.Task<int>> f) =>
        global::Flap.CommandModule.middlewareTask(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.Context, global::Microsoft.FSharp.Core.FSharpFunc<global::Flap.Context, global::System.Threading.Tasks.Task<int>>, global::System.Threading.Tasks.Task<int>>((v1, v2) => f(v1, ((v3) => v2.Invoke(v3)))), c);

    /// <summary>
    /// `middlewareHere` with `Task` in place of `int`.
    /// </summary>
    public static global::Flap.Command MiddlewareTaskHere(this global::Flap.Command c, global::System.Func<global::Flap.Context, global::System.Func<global::Flap.Context, global::System.Threading.Tasks.Task<int>>, global::System.Threading.Tasks.Task<int>> f) =>
        global::Flap.CommandModule.middlewareTaskHere(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.Context, global::Microsoft.FSharp.Core.FSharpFunc<global::Flap.Context, global::System.Threading.Tasks.Task<int>>, global::System.Threading.Tasks.Task<int>>((v1, v2) => f(v1, ((v3) => v2.Invoke(v3)))), c);

    /// <summary>
    /// `App.parse` for a command with the default settings: prints help/version/errors and exits like clap. Not
    /// available under Fable; use `parseIn` or `tryParse` there.
    /// </summary>
    public static global::Flap.Matches Parse(this global::Flap.Command cmd, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.CommandModule.parse(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);

    /// <summary>
    /// `App.parseIn` for a command with the default settings.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Matches, int> ParseIn(this global::Flap.Command cmd, global::Flap.RunIo io, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.CommandModule.parseIn(io, input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Matches, int, global::Flap.Matches, int>(result, v2 => v2, v3 => v3);
    }

    /// <summary>
    /// `App.parseWithConfigFiles` for a command with the default settings. .NET only.
    /// </summary>
    public static global::Flap.Matches ParseWithConfigFiles(this global::Flap.Command cmd, global::Flap.ConfigSearch search, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.CommandModule.parseWithConfigFiles(search, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);

    /// <summary>
    /// Make this subcommand a passthrough: help, man pages, docs, the spec and completions describe it in full
    /// (its own args, flags and subcommands), but the parser does not read what follows its name. Every word
    /// after it, `--help` and `--` included, is forwarded untouched to `Matches.externalArgs` of the
    /// subcommand&apos;s matches and, with handlers, to `Context.External` as `(name, words)`. The parent&apos;s global
    /// args do not apply inside it, so `Command.check` does not compare its flags with the globals (a clash is
    /// not an error) and its help does not list them. This is what a plugin stub is: the real program
    /// parses its own command line.
    /// </summary>
    public static global::Flap.Command Passthrough(this global::Flap.Command c) =>
        global::Flap.CommandModule.passthrough(c);

    /// <summary>
    /// Let subcommands answer `-V` and `--version` too, printing the version they inherit from their parent, with
    /// the subcommand&apos;s own path (`app sub 1.2.3`). A subcommand with its own `version` keeps it. Opt-in, like
    /// clap&apos;s `propagate_version`: `Command.check` then reports a subcommand arg that uses `-V` or `--version`,
    /// which would hide the built-in flag.
    /// </summary>
    public static global::Flap.Command PropagateVersion(this global::Flap.Command c) =>
        global::Flap.CommandModule.propagateVersion(c);

    /// <summary>
    /// `App.run` for a command with the default settings: parse the real process arguments, run the handler of
    /// the deepest matched command and return its exit code (return it from `main`). Not available under Fable;
    /// use `runWith` there.
    /// </summary>
    public static int Run(this global::Flap.Command cmd, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.CommandModule.run(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);

    /// <summary>
    /// `App.runIn` for a command with the default settings.
    /// </summary>
    public static int RunIn(this global::Flap.Command cmd, global::Flap.RunIo io, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.CommandModule.runIn(io, input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);

    /// <summary>
    /// `App.runTask` for a command with the default settings. .NET only.
    /// </summary>
    public static global::System.Threading.Tasks.Task<int> RunTask(this global::Flap.Command cmd, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.CommandModule.runTask(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);

    /// <summary>
    /// `App.runTaskIn` for a command with the default settings.
    /// </summary>
    public static global::System.Threading.Tasks.Task<int> RunTaskIn(this global::Flap.Command cmd, global::Flap.RunIo io, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.CommandModule.runTaskIn(io, input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);

    /// <summary>
    /// `App.runTaskWith` for a command with the default settings.
    /// </summary>
    public static global::System.Threading.Tasks.Task<int> RunTaskWith(this global::Flap.Command cmd, global::Flap.RunIo io, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.CommandModule.runTaskWith(io, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);

    /// <summary>
    /// `App.runWith` for a command with the default settings.
    /// </summary>
    public static int RunWith(this global::Flap.Command cmd, global::Flap.RunIo io, global::System.Collections.Generic.IEnumerable<string> argv) =>
        global::Flap.CommandModule.runWith(io, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);

    /// <summary>
    /// Show where each arg can be set in a config file, like `[env: ..]`: `--port &lt;PORT&gt;  [config: server.port]`
    /// (opt-in; subcommands inherit it). The key is the arg&apos;s own: a subcommand arg shows `remote.add.url`, an
    /// inherited global the root-level key. Args that are not read from config (`Arg.noConfig`, positionals
    /// without `Arg.configKey`, `-h`, `-V`) and args with `Arg.hideConfigKey` show nothing. Help, man pages and
    /// the spec carry it; without this call they are unchanged.
    /// </summary>
    public static global::Flap.Command ShowConfigKeys(this global::Flap.Command c) =>
        global::Flap.CommandModule.showConfigKeys(c);

    /// <summary>
    /// List args and subcommands alphabetically within each heading, instead of in the order they were added.
    /// Args are sorted by long name (or short name, or id) and commands by name, ignoring case; `displayOrder`
    /// still comes first. Opt-in. Subcommands inherit it. `-h` and `-V` stay last.
    /// </summary>
    public static global::Flap.Command SortHelp(this global::Flap.Command c) =>
        global::Flap.CommandModule.sortHelp(c);

    /// <summary>
    /// Read options only up to the first positional: from there on every word is a positional value, even one that
    /// looks like an option (`--verbose`, `-x`, `--help`, `--`). For wrapper tools such as `time`, `sudo` or `xargs`:
    /// `wrap --quiet cmd --flag x` has `quiet` and the positionals `cmd`, `--flag`, `x`, where `--flag` belongs to
    /// the wrapped program (cobra&apos;s `SetInterspersed(false)`, getopt&apos;s `+`). The command needs a positional that
    /// takes several values (`Arg.numArgs 1 n` or `trailingVarArg`) for the rest; a subcommand name still selects the
    /// subcommand, which uses its own setting. Not inherited, off by default; `Command.check` rejects it on a
    /// command with no positionals and no subcommands.
    /// </summary>
    public static global::Flap.Command StopAtFirstPositional(this global::Flap.Command c) =>
        global::Flap.CommandModule.stopAtFirstPositional(c);

    /// <summary>C# twin of <c>Command.subcommand</c>.</summary>
    public static global::Flap.Command Subcommand(this global::Flap.Command c, global::Flap.Command s) =>
        global::Flap.CommandModule.subcommand(s, c);

    /// <summary>
    /// When a subcommand is given, don&apos;t enforce this command&apos;s required args or required groups
    /// (for tools like `tool &lt;input&gt;` that also have `tool completions &lt;shell&gt;`).
    /// </summary>
    public static global::Flap.Command SubcommandNegatesRequired(this global::Flap.Command c) =>
        global::Flap.CommandModule.subcommandNegatesRequired(c);

    /// <summary>
    /// A subcommand name ends the values of a multi-value option once it has the values it needs: with
    /// `--files a b` taking up to ten values, `app --files a b sub` is `sub` the subcommand, not a third file
    /// (clap&apos;s `subcommand_precedence_over_arg`). The first value is always a value (`--files sub`). Off by
    /// default; `Command.check` rejects it on a command without subcommands.
    /// </summary>
    public static global::Flap.Command SubcommandPrecedenceOverArg(this global::Flap.Command c) =>
        global::Flap.CommandModule.subcommandPrecedenceOverArg(c);

    /// <summary>C# twin of <c>Command.subcommandRequired</c>.</summary>
    public static global::Flap.Command SubcommandRequired(this global::Flap.Command c) =>
        global::Flap.CommandModule.subcommandRequired(c);

    /// <summary>C# twin of <c>Command.subcommands</c>.</summary>
    public static global::Flap.Command Subcommands(this global::Flap.Command c, global::System.Collections.Generic.IEnumerable<global::Flap.Command> xs) =>
        global::Flap.CommandModule.subcommands(global::Flap.CSharp.Fs.ListFrom<global::Flap.Command, global::Flap.Command>(xs, v1 => v1), c);

    /// <summary>
    /// Parse without side effects and without environment variables: the way to use Flap as a plain
    /// parser. The result is `Matches` or a `ParseError` that is data (draw it with `ParseError.render*`).
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Matches, global::Flap.ParseError> TryParse(this global::Flap.Command cmd, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.CommandModule.tryParse(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Matches, global::Flap.ParseError, global::Flap.Matches, global::Flap.ParseError>(result, v2 => v2, v3 => v3);
    }

    /// <summary>
    /// `App.tryParseAll` for a command with the default settings.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Matches, global::System.Collections.Generic.IReadOnlyList<global::Flap.ParseError>> TryParseAll(this global::Flap.Command cmd, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.CommandModule.tryParseAll(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Matches, global::Microsoft.FSharp.Collections.FSharpList<global::Flap.ParseError>, global::Flap.Matches, global::System.Collections.Generic.IReadOnlyList<global::Flap.ParseError>>(result, v2 => v2, v3 => global::Flap.CSharp.Fs.ListTo<global::Flap.ParseError, global::Flap.ParseError>(v3, v4 => v4));
    }

    /// <summary>
    /// `App.tryParseAllIn` for a command with the default settings.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Matches, global::System.Collections.Generic.IReadOnlyList<global::Flap.ParseError>> TryParseAllIn(this global::Flap.Command cmd, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.CommandModule.tryParseAllIn(input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Matches, global::Microsoft.FSharp.Collections.FSharpList<global::Flap.ParseError>, global::Flap.Matches, global::System.Collections.Generic.IReadOnlyList<global::Flap.ParseError>>(result, v2 => v2, v3 => global::Flap.CSharp.Fs.ListTo<global::Flap.ParseError, global::Flap.ParseError>(v3, v4 => v4));
    }

    /// <summary>
    /// `App.tryParseIn` for a command with the default settings.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Matches, global::Flap.ParseError> TryParseIn(this global::Flap.Command cmd, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.CommandModule.tryParseIn(input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Matches, global::Flap.ParseError, global::Flap.Matches, global::Flap.ParseError>(result, v2 => v2, v3 => v3);
    }

    /// <summary>
    /// `App.tryParsePartial` for a command with the default settings.
    /// </summary>
    public static (global::Flap.Matches, global::System.Collections.Generic.IReadOnlyList<global::Flap.ParseError>) TryParsePartial(this global::Flap.Command cmd, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.CommandModule.tryParsePartial(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);
        return (result.Item1, global::Flap.CSharp.Fs.ListTo<global::Flap.ParseError, global::Flap.ParseError>(result.Item2, v2 => v2));
    }

    /// <summary>
    /// `App.tryParsePartialIn` for a command with the default settings.
    /// </summary>
    public static (global::Flap.Matches, global::System.Collections.Generic.IReadOnlyList<global::Flap.ParseError>) TryParsePartialIn(this global::Flap.Command cmd, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.CommandModule.tryParsePartialIn(input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);
        return (result.Item1, global::Flap.CSharp.Fs.ListTo<global::Flap.ParseError, global::Flap.ParseError>(result.Item2, v2 => v2));
    }

    /// <summary>
    /// `tryParseIn` with an environment lookup for `Arg.env` and nothing else.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Matches, global::Flap.ParseError> TryParseWith(this global::Flap.Command cmd, global::System.Func<string, string?> env, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.CommandModule.tryParseWith(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpOption<string>>((v1) => global::Flap.CSharp.Fs.OptionFromRef<string, string>(env(v1), v2 => v2)), global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v3 => v3), cmd);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Matches, global::Flap.ParseError, global::Flap.Matches, global::Flap.ParseError>(result, v4 => v4, v5 => v5);
    }

    /// <summary>
    /// `App.tryRun` for a command with the default settings.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Invocation, global::Flap.ParseError> TryRun(this global::Flap.Command cmd, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.CommandModule.tryRun(global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Invocation, global::Flap.ParseError, global::Flap.Invocation, global::Flap.ParseError>(result, v2 => v2, v3 => v3);
    }

    /// <summary>
    /// `App.tryRunIn` for a command with the default settings.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Invocation, global::Flap.ParseError> TryRunIn(this global::Flap.Command cmd, global::Flap.ParseInput input, global::System.Collections.Generic.IEnumerable<string> argv)
    {
        var result = global::Flap.CommandModule.tryRunIn(input, global::Flap.CSharp.Fs.ListFrom<string, string>(argv, v1 => v1), cmd);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Invocation, global::Flap.ParseError, global::Flap.Invocation, global::Flap.ParseError>(result, v2 => v2, v3 => v3);
    }

    /// <summary>
    /// Add a check across several arguments. It runs after the whole command line has parsed without a
    /// built-in error, on the `Matches` of this command (including `Sub`), outermost command first; the first
    /// `Error` becomes a `Custom` parse error (exit code 2) with this command&apos;s usage. Can be repeated.
    /// Use `Matches.tryGet` for typed access: `Matches.get` throws when the arg is absent.
    /// </summary>
    public static global::Flap.Command Validate(this global::Flap.Command c, global::System.Func<global::Flap.Matches, string?> f) =>
        global::Flap.CommandModule.validate(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<global::Flap.Matches, global::Microsoft.FSharp.Core.FSharpResult<global::Microsoft.FSharp.Core.Unit, string>>((v1) => global::Flap.CSharp.Fs.UnitResultFrom<string, string>(f(v1), v2 => v2)), c);

    /// <summary>C# twin of <c>Command.version</c>.</summary>
    public static global::Flap.Command Version(this global::Flap.Command c, string v) =>
        global::Flap.CommandModule.version(v, c);

    /// <summary>
    /// Also show short help for the Windows-style `-?` and `/?`, as `-h` does. Opt-in. Only the whole words
    /// `-?` and `/?` count: `-v?` is still an unknown argument, and after `--` they are plain values.
    /// `Command.check` reports an arg that uses `-?` as its short flag, which the alias would hide. Subcommands
    /// inherit it; it does nothing on a command with `disableHelpFlag`.
    /// </summary>
    public static global::Flap.Command WindowsHelp(this global::Flap.Command c) =>
        global::Flap.CommandModule.windowsHelp(c);

}
