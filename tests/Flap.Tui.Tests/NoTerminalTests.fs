module Flap.Tui.Tests.NoTerminalTests

open Xunit
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

let private terminal =
    { StdinIsTerminal = true
      OutputIsTerminal = true
      Ci = false
      Term = Some "xterm-256color" }

[<Fact>]
let ``a terminal runs whatever the fallback`` () =
    for fallback in [ NoTerminal.Fail; NoTerminal.StaticView(size 80 24); NoTerminal.Custom ] do
        Assert.Equal(Launch.Run, NoTerminal.decide terminal fallback)

[<Fact>]
let ``an unset TERM is not a reason`` () =
    Assert.Equal(Launch.Run, NoTerminal.decide { terminal with Term = None } NoTerminal.Fail)

[<Fact>]
let ``fails by default with a message`` () =
    let env = { terminal with StdinIsTerminal = false }

    Assert.Equal(
        Launch.Fail "An interactive terminal is needed (stdin is not a terminal).",
        NoTerminal.decide env NoTerminal.Fail
    )

[<Fact>]
let ``each reason is named`` () =
    Assert.Equal<string list>([ "stdin is not a terminal" ], NoTerminal.reasons { terminal with StdinIsTerminal = false })
    Assert.Equal<string list>([ "the output is not a terminal" ], NoTerminal.reasons { terminal with OutputIsTerminal = false })
    Assert.Equal<string list>([ "this is a CI run (CI is set)" ], NoTerminal.reasons { terminal with Ci = true })
    Assert.Equal<string list>([ "TERM is dumb" ], NoTerminal.reasons { terminal with Term = Some "dumb" })
    Assert.Equal<string list>([ "TERM is dumb" ], NoTerminal.reasons { terminal with Term = Some " DUMB " })
    Assert.Empty(NoTerminal.reasons terminal)

[<Fact>]
let ``several reasons are joined`` () =
    let env =
        { StdinIsTerminal = false
          OutputIsTerminal = false
          Ci = true
          Term = Some "dumb" }

    Assert.Equal(
        Launch.Fail
            "An interactive terminal is needed (stdin is not a terminal; the output is not a terminal; this is a CI run (CI is set); TERM is dumb).",
        NoTerminal.decide env NoTerminal.Fail
    )

[<Fact>]
let ``the static view fallback carries its size`` () =
    let env = { terminal with Ci = true }
    Assert.Equal(Launch.UseStaticView(size 100 30), NoTerminal.decide env (NoTerminal.StaticView(size 100 30)))

[<Fact>]
let ``the custom fallback hands over`` () =
    Assert.Equal(Launch.UseCustom, NoTerminal.decide { terminal with OutputIsTerminal = false } NoTerminal.Custom)
