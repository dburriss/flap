// The C# twin of samples/Flap.Handlers: the same command tree, written against Flap.CSharp.
// Try it:
//   handlers-cs hello --name Ada       (or just `handlers-cs --name Ada`: hello is the default command)
//   handlers-cs hello --who Ada         (deprecated alias: warns on stderr, still works)
//   handlers-cs wait --seconds 30       (press Ctrl+C once: it stops with code 130)
//   handlers-cs fail                    (error: ..., exit code 74)
//   handlers-cs -v hello                (a before hook and a timing middleware log to stderr)
//   handlers-cs report --width 30       (a table, drawn with Flap.Console)
using System.Diagnostics;
using System.Threading.Tasks;
using Flap;
using Flap.CSharp;

namespace HandlersCs;

public static class Sample
{
    private static Command Hello()
    {
        var name = FlapArg.Create("name")
            .Short('n')
            .Long("name")
            // `--who` still works, but warns on stderr: `warning: alias '--who' of '--name' is deprecated: ...`.
            .DeprecatedAlias("who", "renamed to --name")
            .DefaultValue("world")
            .Typed(FlapValue.String);

        return FlapCommand.Create("hello")
            .About("Say hello")
            .ArgKey(name)
            .Handler(ctx =>
            {
                ctx.Write("hello, " + ctx.Get(name) + "\n");
                return 0;
            });
    }

    private static Command Wait()
    {
        var seconds = FlapArg.Create("seconds").Long("seconds").DefaultValue("5").Typed(FlapValue.Int);

        return FlapCommand.Create("wait")
            .About("Wait, and stop cleanly on Ctrl+C")
            .ArgKey(seconds)
            .HandlerTask(async ctx =>
            {
                ctx.Write("waiting (Ctrl+C to stop)\n");
                // The token is cancelled by the first Ctrl+C.
                await Task.Delay(ctx.Get(seconds) * 1000, ctx.Cancel);
                ctx.Write("done\n");
                return 0;
            });
    }

    private static Command Report()
    {
        var width = FlapArg.Create("width").Long("width").DefaultValue("40").Typed(FlapValue.Int);

        return FlapCommand.Create("report")
            .About("Print a table, drawn with Flap.Console")
            .ArgKey(width)
            .Handler(ctx =>
            {
                // Flap.CSharp mirrors Flap.Console too: ConsoleTable is the C# twin of the F# Table module.
                var table = ConsoleTable.Empty
                    .Column("Item")
                    .Column("Qty")
                    .Row(new[] { "apple", "3" })
                    .Row(new[] { "pear", "12" });
                ctx.Write(table.Render(ctx.Get(width)) + "\n");
                return 0;
            });
    }

    private static Command Fail() =>
        FlapCommand.Create("fail")
            .About("Fail with an error and an exit code")
            .HandlerResult(_ =>
                Result<int, HandlerError>.Fail(
                    FlapHandlerError.Fail("the disk is full").WithTip("free some space").WithCode(74)));

    public static Command Root()
    {
        var verbose = FlapArg.Create("verbose")
            .Short('v')
            .Long("verbose")
            .Flag()
            .Global()
            .Help("Log what is happening to stderr");

        return FlapCommand.Create("handlers")
            .Version("0.1.0")
            .About("Handlers, async and Ctrl+C")
            // `handlers --name Ada` is `handlers hello --name Ada`.
            .DefaultSubcommand("hello")
            .Arg(verbose)
            // Middleware on the root wraps every subcommand's handler: here it times the command.
            .Middleware((ctx, next) =>
            {
                var clock = Stopwatch.StartNew();
                var code = next(ctx);
                if (ctx.Flag("verbose"))
                {
                    ctx.WriteError($"took {clock.ElapsedMilliseconds} ms, exit code {code}\n");
                }
                return code;
            })
            // A hook before every handler: a place to set up logging from -v. Return null to carry on, or a
            // HandlerError to stop.
            .Before(ctx =>
            {
                if (ctx.Flag("verbose"))
                {
                    ctx.WriteError("running " + string.Join(" ", ctx.Path) + "\n");
                }
                return null;
            })
            .Subcommand(Hello())
            .Subcommand(Wait())
            .Subcommand(Report())
            .Subcommand(Fail());
    }

    public static int Main(string[] args) => Root().Run(args);
}
