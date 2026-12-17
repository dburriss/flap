/// `ctx.Occurrences(id)` in a handler: what was typed on the command line, one list of values per appearance, found
/// on the nearest command that has the arg (as `ctx.Get` finds it).
module Flap.CSharp.Tests.ContextOccurrencesTests

open System
open Xunit
open Flap
open Flap.CSharp
open Flap.Testing

// F# record fields (`Arg.Long`, `Command.Handler`) hide extension methods of the same name in F#, not in C#.
let private long (name: string) (a: Arg) = FlapArg.Long(a, name)

/// "1,2;3": the appearances, separated by `;`, each with its values separated by `,`.
let private show (ctx: Context) : string =
    ctx.Occurrences "n" |> Seq.map (fun o -> String.concat "," o) |> String.concat ";"

let private reporter (name: string) =
    FlapCommand.Handler(FlapCommand.Create name, Func<Context, int>(fun ctx -> ctx.Write(show ctx); 0))

/// A root with `--n` (repeatable, env `N`, default `d`; global when `isGlobal`) and subcommands that report it.
let private app (isGlobal: bool) : App =
    let n =
        FlapArg.Create("n") |> long "n" |> fun a -> FlapArg.Env(FlapArg.Append(a.DefaultValue "d"), "N")
    let n = if isGlobal then FlapArg.Global n else n
    App.ofCommand ((FlapCommand.Create "t").Arg(n).Subcommand(reporter "sub"))

let private run (isGlobal: bool) (env: (string * string) list) (argv: string list) : string =
    let r = Cli.run (Cli.defaults |> Cli.withEnv env) argv (app isGlobal)
    Assert.Equal(0, r.ExitCode)
    r.Stdout

[<Fact>]
let ``each appearance on the command line is one entry`` () = Assert.Equal("1;2", run true [] [ "sub"; "--n"; "1"; "--n"; "2" ])

[<Fact>]
let ``a global arg given before the subcommand is seen from it`` () = Assert.Equal("1", run true [] [ "--n"; "1"; "sub" ])

[<Fact>]
let ``a global arg typed before and after the subcommand is both, in order, once each`` () =
    Assert.Equal("1;2;3", run true [] [ "--n"; "1"; "sub"; "--n"; "2"; "--n"; "3" ])

[<Fact>]
let ``an arg only the root has is found from a subcommand`` () =
    // Not global: only the chain knows it from the subcommand.
    Assert.Equal("1;2", run false [] [ "--n"; "1"; "--n"; "2"; "sub" ])

[<Fact>]
let ``a value from the environment or a default is not an occurrence`` () =
    Assert.Equal("", run true [ "N", "from env" ] [ "sub" ])
    Assert.Equal("", run true [] [ "sub" ])

[<Fact>]
let ``an id that no command knows has no occurrences`` () =
    let cmd =
        FlapCommand.Handler(
            FlapCommand.Create("t"),
            Func<Context, int>(fun ctx ->
                ctx.Write(string (ctx.Occurrences "nope").Count)
                0)
        )
    let r = Cli.run Cli.defaults [] (App.ofCommand cmd)
    Assert.Equal("0", r.Stdout)

[<Fact>]
let ``a global arg typed at every level of nested subcommands is each appearance once`` () =
    let n = FlapArg.Create("n") |> long "n" |> fun a -> FlapArg.Global(FlapArg.Append a)
    let deep = reporter "b"
    let mid = (FlapCommand.Create "a").Subcommand deep
    let root = (FlapCommand.Create "t").Arg(n).Subcommand mid
    let r = Cli.run Cli.defaults [ "--n"; "1"; "a"; "--n"; "2"; "b"; "--n"; "3" ] (App.ofCommand root)
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("1;2;3", r.Stdout)
