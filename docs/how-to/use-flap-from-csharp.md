# How to use Flap from C#

`Flap.CSharp` is a thin C# layer over Flap and `Flap.Console`: the same functions as the F# API, written as fluent extension methods, with no F# type in what you call or get back. You describe a command with `FlapCommand` and `FlapArg`, read values with `ctx.Get`, and get a `Result` instead of an F# `Result`. For every function and the rules that map F# to C# see the [C# reference](../reference/csharp.md).

```
dotnet add package Flap.CSharp --prerelease
```

It brings in `Flap`. You need the .NET 10 SDK (the package also targets `netstandard2.1`). Add two `using`s:

```csharp
using Flap;          // the types: Command, Arg, Context, Matches, HandlerError
using Flap.CSharp;   // the functions: FlapCommand, FlapArg, FlapValue, ...
```

## Define and run a command

An `Arg` and a `Command` are built by chaining. `Typed` turns the arg into a typed handle, so a bad value is a usage error with exit code 2 and never reaches your handler:

```csharp
var port = FlapArg.Create("port")
    .Short('p')
    .Long("port")
    .Help("Port to listen on")
    .DefaultValue("8080")
    .Typed(FlapValue.Int);

var serve = FlapCommand.Create("serve")
    .About("Start the server")
    .ArgKey(port)
    .Handler(ctx =>
    {
        ctx.Write($"listening on {ctx.Get(port)}\n");
        return 0;
    });

var root = FlapCommand.Create("myapp")
    .Version("1.0")
    .About("Does things")
    .Subcommand(serve);

return root.Run(args);
```

`Run` parses `args`, runs the handler of the deepest matched command and returns its exit code, so you return it from `Main`. Help, `--version` and errors are printed for you:

```
$ myapp serve
listening on 8080
$ myapp serve --port 9
listening on 9
$ myapp serve --port abc
error: invalid value 'abc' for '--port': not a valid integer

Usage: myapp serve [OPTIONS]
```

`FlapValue` has the same parsers as the F# `Value` (`Int`, `Duration`, `Date`, `Guid`, `Uri`, `Size`, ...) and the combinators to build your own; pass one as a method group, as above. A parser of your own is a `Func<string, Result<T, string>>`:

```csharp
Result<int, string> Even(string s) =>
    int.TryParse(s, out var n) && n % 2 == 0
        ? Result<int, string>.Ok(n)
        : Result<int, string>.Fail("not an even number");

var count = FlapArg.Create("count").Long("count").Typed(Even);
```

## Subcommands, global flags and repeated options

```csharp
var verbose = FlapArg.Create("verbose").Short('v').Long("verbose").Flag().Global();   // also works after a subcommand
var tag = FlapArg.Create("tag").Long("tag").Append();                                // --tag a --tag b

var root = FlapCommand.Create("myapp").Arg(verbose).Arg(tag).Subcommand(serve);
```

In a handler, `ctx.Flag("verbose")`, `ctx.Count(id)` (for an arg made with `Count()`) and `ctx.Get(key)` look at the command being run first and then its parents, so a global arg is found from any subcommand. `ctx.TryGet(key, out var value)` is for a value that may be absent.

## Fail with an exit code

A handler that can fail returns a `Result<int, HandlerError>`. Flap prints the message (and the tip) as an `error:` block and exits with the code:

```csharp
var fail = FlapCommand.Create("fail")
    .HandlerResult(_ => Result<int, HandlerError>.Fail(
        FlapHandlerError.Fail("the disk is full").WithTip("free some space").WithCode(74)));
```

```
$ myapp fail
error: the disk is full

  tip: free some space
```

A `Before` hook runs before the handler of its command and of every subcommand below it (not for help or usage errors). It returns the `HandlerError` to stop the run, or `null` to carry on. A validator, `Arg.Validate` or `Command.Validate`, returns the error message, or `null` when the value is fine:

```csharp
cmd.Before(ctx => ctx.Flag("offline") ? FlapHandlerError.Fail("offline mode").WithCode(3) : null);
```

## Async handlers and Ctrl+C

`HandlerTask` takes a `Func<Context, Task<int>>`. `ctx.Cancel` is cancelled by the first Ctrl+C, and the second exits with code 130:

```csharp
var wait = FlapCommand.Create("wait").HandlerTask(async ctx =>
{
    ctx.Write("waiting (Ctrl+C to stop)\n");
    await Task.Delay(TimeSpan.FromSeconds(30), ctx.Cancel);
    return 0;
});
```

Run such a command with `Run` as before (it waits for the task). `RunTask` returns the `Task<int>` if you want to await it yourself. The F# `Async` variants have no C# twin.

## Parse without running anything

`TryParse` returns a `Result<Matches, ParseError>`: nothing is printed and nothing exits, so it suits tests and your own error handling. Help and `--version` come back as errors with exit code 0, because they stop the run too.

```csharp
var result = cmd.TryParse(argv);
if (result.TryGetValue(out var matches, out var error))
{
    Console.WriteLine($"port {matches.Get(port)}");
    return 0;
}

switch (error.Kind())
{
    case ParseErrorKind.InvalidValue:
        Console.Error.WriteLine($"{error.Argument()} does not accept '{error.Value()}': {error.Reason()}");
        break;
    case ParseErrorKind.UnknownArgument:
        Console.Error.WriteLine($"unknown {error.Argument()}" + (error.Suggestion() is { } s ? $", did you mean {s}?" : ""));
        break;
    default:
        Console.Error.WriteLine(error.Render());   // Flap's own wording, without colour
        break;
}
return error.ExitCode();
```

```
--port does not accept 'abc': not a valid integer
unknown --bogus
```

Switch on `Kind()` and ask for the fields that kind has. Each accessor (`Argument()`, `Arguments()`, `Value()`, `Reason()`, `Related()`, `Suggestion()`, `Tip()`, `Candidates()`) gives `null`, or an empty list, when the case does not have that field, so asking is always safe. You never match on the F# union.

## Find out where a value came from

`Source(id)` says whether a value was typed, came from the environment or config, or is the default; `Occurrences(id)` is what was typed, one list of values per appearance. Both are on `Matches` and on `Context`:

```csharp
matches.Source("port");        // ValueSourceKind.CommandLine, EnvVar, Config or DefaultValue; null if no value
matches.Occurrences("tag");    // [["a"], ["b"]] for --tag a --tag b; empty if it was not typed
ctx.SourceOrigin("port");      // for Config: where it was loaded from, such as a file path
```

Used in a handler, `ctx.Source` finds the value the way `ctx.Get` does (the nearest command that has one), and `ctx.Occurrences` collects what was typed on every command in the chain.

## Check the definition

Call `DebugAssert` once, in a test or at start-up, to fail early on a duplicate id or short flag or a bad setting:

```csharp
root.DebugAssert();
```

`Check` returns the problems as a list instead of throwing.

## Draw tables, colour and prompts with Flap.Console

`Flap.CSharp` mirrors `Flap.Console` too, in classes named `Console` and the F# module: `ConsoleTable`, `ConsoleStyle`, `ConsoleAsk`, `ConsoleDriver`, `ConsoleTerminal`, and so on. Add `using Flap.Console;` for the types.

```csharp
using Flap.Console;
using Flap.CSharp;

// A table. Rendering never adds colour; the width is the room you have.
var table = ConsoleTable.Empty
    .Column("Item").Column("Qty")
    .Row(new[] { "apple", "3" })
    .Row(new[] { "pear", "12" });
ctx.Write(table.Render(40) + "\n");

// Colour: a style is built up and rendered at the colour level of the terminal.
var style = ConsoleStyle.Empty.Bold().Fg(ConsoleColour.Rgb(255, 0, 0));
ctx.Write(style.RenderAt(ColourLevel.TrueColour, "error") + "\n");
```

For a prompt or a spinner you need a terminal. `ConsoleTerminal.System()` is the real one; it reads the console and the environment, so colour, width and `NO_COLOR` follow the user's setup.

```csharp
var terminal = ConsoleTerminal.System();
var env = ConsoleAsk.Env(terminal, ConsoleTerminalInput.System());

// Ask for a name, or take it from an argument that may be missing.
var name = ConsoleAsk.IfMissing(
    ctx.TryString("name"),
    () => env.Text(ConsoleAskText.Config("Name").WithDefault("world")));   // Result<string, PromptError>

// A spinner around some work; the work's value comes back.
var count = terminal.Run(ConsoleSpinner.Dots, "counting", () => Count());
```

When there is no terminal (a pipe, CI) a prompt takes its default and a spinner prints a start and an end line, so the same code runs everywhere.

To test code that prompts or draws, build a terminal that writes to a `StringBuilder` and feed the prompt scripted keys. Nothing reads the console:

```csharp
var output = new StringBuilder();
var terminal = ConsoleTerminal.Create(s => output.Append(s), isTty: true);
var input = ConsoleTerminalInput.Scripted(true, ConsoleTerminalInput.TypeText("Ada").Append(Key.Enter), []);
var answer = ConsoleAsk.Env(terminal, input).Text(ConsoleAskText.Config("Name"));   // Ok("Ada")
```

Where an F# type is the only way in, a hand-written factory stands in for it (`ConsoleColour.Rgb`, `ConsoleTable.AfterRows`, `ConsoleTree.OfFlat`); the [C# reference](../reference/csharp.md#flapconsole) lists them. The [tables](tables.md) and [progress bars](progress-bars.md) how-tos describe the same functions in F#.

## What is not covered

`Flap.CSharp` wraps the parser and its handlers, and `Flap.Console`. Full-screen UIs (`Flap.Tui`), snapshot testing (`Flap.Testing`), plugins, config files and generated documentation are not wrapped. They are F# libraries, so a C# caller can reach them but meets F# types and curried functions. The [C# reference](../reference/csharp.md#not-wrapped) lists what is and is not wrapped.
