/// `ctx.Source(id)` in a handler: where a value came from, found the way `ctx.Get` finds it (the nearest command in
/// the chain that has a value for the arg), so a global arg set on the root is seen from a subcommand.
module Flap.CSharp.Tests.ContextSourceTests

open System
open Xunit
open Flap
open Flap.CSharp
open Flap.Testing

// F# record fields (`Arg.Long`, `Command.Handler`) hide extension methods of the same name in F#, not in C#.
let private long (name: string) (a: Arg) = FlapArg.Long(a, name)

let private describe (ctx: Context) : string =
    let source = ctx.Source "lvl"
    let origin = ctx.SourceOrigin "lvl"
    (if source.HasValue then string source.Value else "none") + "/" + (if isNull origin then "-" else origin)

/// A root with a global `--lvl` (default `d`, env `LVL`) and a subcommand `sub` that reports its source.
let private app () : App =
    let lvl =
        FlapArg.Create("lvl") |> long "lvl" |> fun a -> FlapArg.Global(FlapArg.Env(a.DefaultValue "d", "LVL"))
    let sub =
        FlapCommand.Handler(FlapCommand.Create("sub"), Func<Context, int>(fun ctx -> ctx.Write(describe ctx); 0))
    let none =
        FlapCommand.Handler(FlapCommand.Create("none"), Func<Context, int>(fun ctx -> ctx.Write(describe ctx); 0))
    App.ofCommand ((FlapCommand.Create "t").Arg(lvl).Subcommand(sub).Subcommand none)

let private run (env: (string * string) list) (argv: string list) : string =
    let r = Cli.run (Cli.defaults |> Cli.withEnv env) argv (app ())
    Assert.Equal(0, r.ExitCode)
    r.Stdout

[<Fact>]
let ``a global arg given before the subcommand is seen from it`` () =
    Assert.Equal("CommandLine/-", run [] [ "--lvl"; "x"; "sub" ])

[<Fact>]
let ``a global arg given after the subcommand is seen too`` () =
    Assert.Equal("CommandLine/-", run [] [ "sub"; "--lvl"; "x" ])

[<Fact>]
let ``a default says so`` () = Assert.Equal("DefaultValue/-", run [] [ "sub" ])

[<Fact>]
let ``a value from the environment says so`` () = Assert.Equal("EnvVar/-", run [ "LVL", "e" ] [ "sub" ])

[<Fact>]
let ``the command line wins over the environment`` () =
    Assert.Equal("CommandLine/-", run [ "LVL", "e" ] [ "--lvl"; "x"; "sub" ])

[<Fact>]
let ``an id that no command knows has no source`` () =
    let cmd =
        FlapCommand.Handler(
            FlapCommand.Create("t"),
            Func<Context, int>(fun ctx ->
                ctx.Write(if (ctx.Source "nope").HasValue then "some" else "none")
                0)
        )
    let r = Cli.run Cli.defaults [] (App.ofCommand cmd)
    Assert.Equal("none", r.Stdout)

[<Fact>]
let ``an arg only the root has is found from a subcommand, as ctx.Get finds it`` () =
    // Not global: the subcommand's own matches know nothing of it, only the chain does.
    let rootOnly = FlapArg.Create("rootonly") |> long "rootonly" |> fun a -> a.DefaultValue "d"
    let sub =
        FlapCommand.Handler(
            FlapCommand.Create("sub"),
            Func<Context, int>(fun ctx ->
                let leaf = ctx.Leaf.Source "rootonly"
                let found = ctx.Source "rootonly"
                ctx.Write((if leaf.HasValue then "leaf" else "no-leaf") + "/" + (if found.HasValue then string found.Value else "none"))
                0)
        )
    let app = App.ofCommand ((FlapCommand.Create "t").Arg(rootOnly).Subcommand sub)
    let r = Cli.run Cli.defaults [ "sub" ] app
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("no-leaf/DefaultValue", r.Stdout)
