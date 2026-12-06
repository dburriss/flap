module Flap.Tests.ExtensionHintTests

open Xunit
open Flap

let app =
    Command.create "app"
    |> Command.arg (Arg.create "config" |> Arg.long "config" |> Arg.valueHint (FileWithExt [ "json"; ".yaml" ]))
    |> Command.arg (Arg.create "src" |> Arg.positional 1 |> Arg.valueHint (FileWithExt [ "fs" ]))
    |> Command.arg (Arg.create "any" |> Arg.long "any" |> Arg.valueHint FilePath)

let plain =
    Command.create "app"
    |> Command.arg (Arg.create "any" |> Arg.long "any" |> Arg.valueHint FilePath)
    |> Command.arg (Arg.create "dir" |> Arg.long "dir" |> Arg.valueHint DirPath)

let gen sh = Completions.generate sh (App.ofCommand app)

[<Fact>]
let ``bash filters by extension and keeps directories`` () =
    let s = gen Bash
    Assert.Contains("exts=('json' 'yaml')", s) // the leading dot is dropped
    Assert.Contains("exts=('fs')", s)
    Assert.Contains("local -a opts=() subs=() vals=() exts=()", s)
    Assert.Contains("[[ -d \"$f\" ]]", s)

[<Fact>]
let ``zsh uses _files -g`` () =
    let s = gen Zsh
    Assert.Contains("exts=('json' 'yaml')", s)
    Assert.Contains("_files -g \"*.(${(j:|:)exts})\"", s)
    Assert.Contains("local -a opts subs vals exts", s)

[<Fact>]
let ``fish filters through a helper`` () =
    let s = gen Fish
    Assert.Contains("function __app_flap_ext", s)
    Assert.Contains("-l config -r -f -a '(__app_flap_ext 'json' 'yaml')'", s.Replace("\\'", "'"))
    Assert.Contains("'(__app_flap_ext 'fs')'", s.Replace("\\'", "'"))

[<Fact>]
let ``powershell filters items by extension`` () =
    let s = gen PowerShell
    Assert.Contains("$exts = @('json', 'yaml')", s)
    Assert.Contains("$exts -contains $_.Extension.TrimStart('.')", s)

[<Fact>]
let ``nushell falls back to plain path completion`` () =
    let s = gen Nushell
    Assert.Contains("--config: path", s)
    Assert.DoesNotContain("exts", s)

[<Fact>]
let ``scripts of commands without FileWithExt are unchanged`` () =
    for sh in [ Bash; Zsh; Fish; PowerShell; Nushell ] do
        let s = Completions.generate sh (App.ofCommand plain)
        Assert.DoesNotContain("exts", s)
        Assert.DoesNotContain("_flap_ext", s)
    // FilePath on the same command as FileWithExt still completes every file
    Assert.Contains("f) _files ;;", Completions.generate Zsh (App.ofCommand plain))

[<Fact>]
let ``an empty extension list completes every file`` () =
    let c = Command.create "app" |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.valueHint (FileWithExt []))
    Assert.DoesNotContain("exts=(", Completions.generate Bash (App.ofCommand c))
    Assert.Contains("-r -F", Completions.generate Fish (App.ofCommand c))
