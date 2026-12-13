module Flap.Demo.Tests.VersionTests

open System.IO
open System.Text.RegularExpressions
open Xunit
open Demo.Domain
open Demo.Cli

// The demo set has one version (samples/Flap.Demo/Version.props) that the code repeats in a few places:
// `./publish.sh demo` rewrites them together, and these tests fail when they drift apart.

let private samples = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "samples"))

let private read (relative: string) = File.ReadAllText(Path.Combine(samples, relative))

let private propsVersion () =
    Regex.Match(read "Flap.Demo/Version.props", "<Version>([^<]*)</Version>").Groups.[1].Value

[<Fact>]
let ``the host version and the pinned release are the version in Version.props`` () =
    let v = propsVersion ()
    Assert.False((v = ""))
    Assert.Equal(v, Host.Version)
    Assert.Equal(v, DefaultPlugins.Version)
    Assert.Equal("flap-demo-v" + v, DefaultPlugins.Tag)

[<Fact>]
let ``every project of the set takes its version from Version.props`` () =
    let projects =
        [ "Flap.Demo/Demo.Cli/Demo.Cli.fsproj"
          "Flap.Demo.Plugins/tui/Tui.Cli/Tui.Cli.fsproj"
          "Flap.Demo.Plugins/prompts/Prompts.Cli/Prompts.Cli.fsproj"
          "Flap.Demo.Plugins/ops/Ops.Cli/Ops.Cli.fsproj" ]
    for p in projects do
        let text = read p
        Assert.Contains("Version.props", text)
        Assert.DoesNotContain("<Version>", text)

[<Fact>]
let ``each plugin reports the version of the set`` () =
    let v = propsVersion ()
    for cli in [ "tui/Tui.Cli"; "prompts/Prompts.Cli"; "ops/Ops.Cli" ] do
        let m = Regex.Match(read ("Flap.Demo.Plugins/" + cli + "/Cli.fs"), "Command\\.version \"([^\"]*)\"")
        Assert.True(m.Success, cli)
        Assert.Equal(v, m.Groups.[1].Value)
