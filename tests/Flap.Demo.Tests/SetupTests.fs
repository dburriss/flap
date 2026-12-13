module Flap.Demo.Tests.SetupTests

open System.IO
open Xunit
open Flap
open Flap.Testing
open Flap.Tests.FakePluginEnv
open Demo.Domain
open Demo.Cli
open Flap.Demo.Tests.Fakes

let private snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots", "setup"))

// The snapshots do not name the version: it changes with every release of the set (DefaultPlugins.Version).
let private unversioned (text: string) = text.Replace(DefaultPlugins.Version, "<VERSION>")

let private installedNames (w: World) =
    Plugins.readIndex w.Plugins.Env (Cli.hostOptions w.Deps) |> List.map (fun e -> e.Name)

[<Fact>]
let ``setup runs plugin install with the source, name and pin of each default plugin`` () =
    Assert.Equal<string list>(
        [ "plugin"; "install"; "gh:dburriss/flap"; "--name"; "prompts"; "--pin"; "flap-demo-v" + DefaultPlugins.Version ],
        PluginManager.installArgs DefaultPlugins.prompts false
    )
    Assert.Equal<string list>([ "plugin"; "install"; "nuget:Flap.Demo.Tui"; "--name"; "tui"; "--pin"; DefaultPlugins.Version; "--force" ], PluginManager.installArgs DefaultPlugins.tui true)

[<Fact>]
let ``the tool installs from NuGet, the gh CLI, GitHub and local files, in that order`` () =
    Assert.Equal<string list>([ "nuget"; "gh"; "github"; "local-file" ], DemoSystem.installers |> List.map (fun i -> i.Id))

[<Fact>]
let ``setup installs the default plugins through plugin install, with plain progress lines without a terminal`` () =
    let w = World(Installers = fakeInstallers)
    let r = Cli.run Cli.defaults [ "setup" ] w.App
    Assert.Equal(0, r.ExitCode)
    Assert.Equal("", r.Stdout)
    Assert.Equal<string list>([ "ops"; "prompts"; "tui" ], installedNames w)
    Snapshot.verify snapshots "install.txt" (unversioned w.StatusText)

[<Fact>]
let ``installed plugins are recorded like any other: plugin list shows them with their pins`` () =
    let w = World(Installers = fakeInstallers)
    Cli.run Cli.defaults [ "setup" ] w.App |> ignore
    let r = runPlugins w.Plugins.Env [] [ "plugin"; "list"; "--output"; "json" ] w.App
    Assert.Equal(0, r.ExitCode)
    Assert.Contains("flap-demo-v" + DefaultPlugins.Version, r.Stdout)
    Assert.Contains("\"name\": \"prompts\"", r.Stdout)

[<Fact>]
let ``a second setup skips what is installed`` () =
    let w = World(Installers = fakeInstallers)
    Cli.run Cli.defaults [ "setup" ] w.App |> ignore
    let w2Status = World(Installers = fakeInstallers)
    // Same plugin environment, fresh status terminal.
    let deps = { w.Deps with Status = w2Status.Deps.Status }
    let r = Cli.run Cli.defaults [ "setup" ] (Cli.root deps)
    Assert.Equal(0, r.ExitCode)
    Snapshot.verify snapshots "again.txt" (unversioned w2Status.StatusText)

[<Fact>]
let ``a failing plugin does not stop the others and fails the run`` () =
    let w =
        World(Installers = [ fakeInstaller "nuget" "nuget:" None; fakeInstaller "gh" "ghcli:" None; fakeInstaller "github" "gh:" (Some "404 Not Found") ])
    let r = Cli.run Cli.defaults [ "setup" ] w.App
    Assert.Equal(1, r.ExitCode)
    Assert.Equal<string list>([ "ops"; "tui" ], installedNames w)
    Snapshot.verify snapshots "failure.txt" (unversioned (w.StatusText + "--- stderr\n" + r.Stderr))

[<Fact>]
let ``without setup the welcome and the help say how to install the default plugins, and stop once installed`` () =
    let w = World(Installers = fakeInstallers)
    Assert.Contains("run 'flap-demo setup'", (Cli.run Cli.defaults [] w.App).Stderr)
    Assert.Contains("run 'flap-demo setup'", (Cli.run (Cli.defaults |> Cli.withWidth 200) [ "--help" ] w.App).Stdout)
    Cli.run Cli.defaults [ "setup" ] w.App |> ignore
    Assert.Equal("", (Cli.run Cli.defaults [] w.App).Stderr)
    Assert.DoesNotContain("flap-demo setup'", (Cli.run (Cli.defaults |> Cli.withWidth 200) [ "--help" ] w.App).Stdout)
