module Flap.Tests.DirectiveTests

open Xunit
open Flap

let app =
    Command.create "app"
    |> Command.arg (Arg.create "level" |> Arg.long "level" |> Arg.possibleValues [ "trace"; "debug"; "info" ] |> Arg.keepOrder)
    |> Command.arg (Arg.create "set" |> Arg.long "set" |> Arg.completerValues (fun _ -> [ "a=" ]) |> Arg.noSpace |> Arg.noFileFallback)
    |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "z"; "a" ])
    |> Command.arg (Arg.create "pos" |> Arg.positional 1 |> Arg.possibleValues [ "two"; "one" ] |> Arg.keepOrder)

let plain =
    Command.create "app"
    |> Command.arg (Arg.create "mode" |> Arg.long "mode" |> Arg.possibleValues [ "z"; "a" ])
    |> Command.arg (Arg.create "dyn" |> Arg.long "dyn" |> Arg.completerValues (fun _ -> []))

let gen sh = Completions.generate sh (App.ofCommand app)

[<Fact>]
let ``the helpers set and compose directives`` () =
    let a = Arg.create "x" |> Arg.noSpace |> Arg.keepOrder
    Assert.Equal({ NoSpace = true; NoFileFallback = false; KeepOrder = true }, a.Directive)
    Assert.Equal(Directive.none, (Arg.create "x").Directive)
    Assert.Equal({ NoSpace = false; NoFileFallback = true; KeepOrder = false }, (Arg.create "x" |> Arg.noFileFallback).Directive)
    let d = { Directive.none with NoSpace = true }
    Assert.Equal(d, (Arg.create "x" |> Arg.directive d).Directive)

[<Fact>]
let ``bash records the directive per value and applies it with compopt`` () =
    let s = gen Bash
    Assert.Contains("'app,--level') vals=('trace' 'debug' 'info'); dir=o ;;", s)
    Assert.Contains("'app,--set') dyn=1; dir=nf ;;", s)
    Assert.DoesNotContain("'app,--mode') vals=('z' 'a'); dir", s)
    Assert.Contains("compopt -o nospace", s)
    Assert.Contains("compopt +o default +o bashdefault", s)
    Assert.Contains("compopt -o nosort", s)
    Assert.Contains("pos", s)

[<Fact>]
let ``bash applies a positional's directive`` () =
    Assert.Contains("vals=('two' 'one'); dir=o", gen Bash)

[<Fact>]
let ``zsh adds compadd options`` () =
    let s = gen Zsh
    Assert.Contains("dir=o", s)
    Assert.Contains("cadd+=( -S '' )", s)
    Assert.Contains("cadd+=( -V values )", s)
    Assert.Contains("compadd \"${cadd[@]}\" -- \"${vals[@]}\"", s)
    Assert.Contains("compadd \"${cadd[@]}\" -d dd --", s)

[<Fact>]
let ``fish passes -k only for keepOrder args`` () =
    let lines = (gen Fish).Split('\n')
    Assert.EndsWith(" -k", lines |> Array.find (fun l -> l.Contains "-l level"))
    Assert.False((lines |> Array.find (fun l -> l.Contains "-l mode")).EndsWith " -k")
    Assert.False((lines |> Array.find (fun l -> l.Contains "-l set")).EndsWith " -k")
    Assert.True(lines |> Array.exists (fun l -> l.Contains "__app_flap_ctx app 0 0" && l.EndsWith " -k"))

[<Fact>]
let ``nushell returns an options record for keepOrder`` () =
    let s = gen Nushell
    Assert.Contains("{ options: { sort: false }, completions: [ \"trace\" \"debug\" \"info\" ] }", s)
    Assert.Contains("def \"nu-complete app mode\" [] { [ \"z\" \"a\" ] }", s)

[<Fact>]
let ``powershell keeps the generated order and has no directive code`` () =
    let s = gen PowerShell
    Assert.DoesNotContain("compopt", s)
    // the same script as for the app without any directive set
    let stripped = { app with Args = app.Args |> List.map (fun a -> { a with Directive = Directive.none }) }
    Assert.Equal(Completions.generate PowerShell (App.ofCommand stripped), s)

[<Fact>]
let ``keepOrder on a runtime completer reaches nushell`` () =
    let c = Command.create "app" |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.completerValues (fun _ -> []) |> Arg.keepOrder)
    Assert.Contains("{ options: { sort: false }, completions: $in }", Completions.generate Nushell (App.ofCommand c))
    Assert.Contains("dyn=1; dir=o", Completions.generate Bash (App.ofCommand c))

[<Fact>]
let ``scripts without directives are unchanged`` () =
    for sh in [ Bash; Zsh; Fish; PowerShell; Nushell ] do
        let s = Completions.generate sh (App.ofCommand plain)
        Assert.DoesNotContain("dir=", s)
        Assert.DoesNotContain("cadd", s)
        Assert.DoesNotContain("compopt -o nospace", s)
        Assert.DoesNotContain("sort: false", s)
    Assert.DoesNotContain(" -k", Completions.generate Fish (App.ofCommand plain))
