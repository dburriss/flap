// The C# twin of samples/Flap.Handlers: the same command tree, written against Flap.CSharp.
// Try it:
//   handlers-cs hello --name Ada       (or just `handlers-cs --name Ada`: hello is the default command)
//   handlers-cs hello --who Ada         (deprecated alias: warns on stderr, still works)
//   handlers-cs wait --seconds 30       (press Ctrl+C once: it stops with code 130)
//   handlers-cs fail                    (error: ..., exit code 74)
//   handlers-cs -v hello                (a before hook and a timing middleware log to stderr)
using System.Diagnostics;
using System.Threading.Tasks;
using Flap;
using Flap.CSharp;
using Microsoft.FSharp.Core;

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
                ctx.Out.Invoke("hello, " + ctx.Get(name) + "\n");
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
                ctx.Out.Invoke("waiting (Ctrl+C to stop)\n");
                // The token is cancelled by the first Ctrl+C.
                await Task.Delay(ctx.Get(seconds) * 1000, ctx.Cancel);
                ctx.Out.Invoke("done\n");
                return 0;
            });
    }

    private static Command Fail() =>
        FlapCommand.Create("fail")
            .About("Fail with an error and an exit code")
            .HandlerResult(_ =>
                FSharpResult<int, HandlerError>.NewError(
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
                    ctx.Err.Invoke($"took {clock.ElapsedMilliseconds} ms, exit code {code}\n");
                }
                return code;
            })
            // A hook before every handler: a place to set up logging from -v.
            .Before(ctx =>
            {
                if (ctx.Flag("verbose"))
                {
                    ctx.Err.Invoke("running " + string.Join(" ", ctx.Path) + "\n");
                }
                return FSharpResult<Unit, HandlerError>.NewOk(null!);
            })
            .Subcommand(Hello())
            .Subcommand(Wait())
            .Subcommand(Fail());
    }

    public static int Main(string[] args) => Root().Run(args);
}
