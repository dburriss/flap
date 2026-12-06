module Flap.Tests.PluginHostTests

open Xunit
open Flap

let private env (vars: (string * string) list) = fun k -> vars |> List.tryFind (fun (n, _) -> n = k) |> Option.map snd

let private contract =
    [ "FLAP_PLUGIN_API", "1"; "FLAP_PLUGIN_HOST", "app"; "FLAP_PLUGIN_NAME", "foo"; "FLAP_PLUGIN_HOST_BIN", "/usr/bin/app" ]

[<Fact>]
let ``reads the contract when the host and name match`` () =
    Assert.Equal(Some { Host = "app"; Name = "foo"; HostBin = Some "/usr/bin/app"; Api = 1 }, PluginHost.tryRead "app" "foo" (env contract))

[<Fact>]
let ``HostBin is optional`` () =
    let vars = contract |> List.filter (fun (k, _) -> k <> "FLAP_PLUGIN_HOST_BIN")
    Assert.Equal(None, (PluginHost.tryRead "app" "foo" (env vars)).Value.HostBin)

[<Fact>]
let ``variables meant for another host or plugin are ignored`` () =
    Assert.Equal(None, PluginHost.tryRead "other" "foo" (env contract))
    Assert.Equal(None, PluginHost.tryRead "app" "bar" (env contract))
    Assert.False(PluginHost.isFor "other" "foo" (env contract))

[<Fact>]
let ``nothing without the variables`` () =
    Assert.Equal(None, PluginHost.tryRead "app" "foo" (env []))
    Assert.False(PluginHost.isFor "app" "foo" (env []))

[<Fact>]
let ``an API version that is not a number is no contract`` () =
    let vars = contract |> List.map (fun (k, v) -> if k = "FLAP_PLUGIN_API" then k, "x" else k, v)
    Assert.Equal(None, PluginHost.tryRead "app" "foo" (env vars))
    Assert.True(PluginHost.isFor "app" "foo" (env vars))
