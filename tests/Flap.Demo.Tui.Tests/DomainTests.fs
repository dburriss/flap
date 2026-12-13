module Flap.Demo.Tui.Tests.DomainTests

open Xunit
open Tui.Domain

let private fleet = SampleFleet.services
let private web = fleet |> List.find (fun s -> s.Name = "web")

[<Fact>]
let ``the sample fleet is fixed and the summary counts it`` () =
    let s = Browse.summary fleet
    Assert.Equal({ Total = 12; Healthy = 9; Degraded = 2; Down = 1 }, s)
    Assert.Equal<Service list>(fleet, SampleFleet.fleet.Services())

[<Fact>]
let ``versions compare as numbers and the next patch is one up`` () =
    Assert.True(Version.compare "1.10.0" "1.9.9" > 0)
    Assert.True(Version.compare "0.9.14" "0.9.2" > 0)
    Assert.Equal("1.4.3", Version.nextPatch "1.4.2")
    Assert.Equal(None, Version.tryParse "1.0")
    Assert.Equal(None, Version.tryParse "a.b.c")
    // digits of other scripts are not numbers here (and must not throw)
    Assert.Equal(None, Version.tryParse "\u0661.\u0662.\u0663")

[<Fact>]
let ``latency sorts as a number with a service that is down last, status worst first`` () =
    let byLatency = fleet |> List.sortWith (Browse.compareBy ServiceColumn.Latency) |> List.map (fun s -> s.Name)
    Assert.Equal("gateway", List.head byLatency)
    Assert.Equal("inventory", List.last byLatency)
    let byStatus = fleet |> List.sortWith (Browse.compareBy ServiceColumn.Health)
    Assert.Equal(Down, (List.head byStatus).Status)
    let byVersion = fleet |> List.sortWith (Browse.compareBy ServiceColumn.Version) |> List.map (fun s -> s.Version)
    Assert.Equal("0.9.14", List.head byVersion)
    Assert.Equal("10.0.2", List.last byVersion)

[<Fact>]
let ``a service's facts and advice follow its status`` () =
    Assert.Equal("Nothing to do.", Browse.advice web)
    let inventory = fleet |> List.find (fun s -> s.Name = "inventory")
    Assert.StartsWith("Down", Browse.advice inventory)
    Assert.Contains(("Latency", "no answer"), Browse.facts inventory)
    Assert.Equal(Fast, Browse.speed web)

[<Fact>]
let ``withStatus keeps only that status`` () =
    let degraded = Browse.withStatus (Some Degraded) fleet |> List.map (fun s -> s.Name)
    Assert.Equal<string list>([ "auth"; "reports" ], degraded)
    Assert.Equal(12, List.length (Browse.withStatus None fleet))

[<Fact>]
let ``the manifest is the same document in YAML and JSON`` () =
    let yaml = Manifest.text Yaml web
    let json = Manifest.text Json web
    Assert.StartsWith("# web.yaml", yaml)
    Assert.Contains("  image: registry.example/web:1.4.2", yaml)
    Assert.Contains("    - name: LOG_LEVEL\n      value: info", yaml)
    Assert.StartsWith("{", json)
    Assert.Contains("\"replicas\": 6,", json)
    Assert.EndsWith("}", json)
    Assert.Equal(Json, Manifest.toggle Yaml)

// --- deploy ---

let private draft services version regions : PlanDeploy.Draft =
    { Services = services; Version = version; Regions = regions; Canary = false }

let private problems (d: PlanDeploy.Draft) =
    match PlanDeploy.check fleet d with
    | Ok _ -> []
    | Error ps -> ps |> List.map (fun p -> p.Field, p.Message)

[<Fact>]
let ``a draft for a service is its next patch in its region`` () =
    let d = PlanDeploy.draftFor [ web ]
    Assert.Equal("web", d.Services)
    Assert.Equal("1.4.3", d.Version)
    Assert.Equal<string list>([ "eu-west" ], d.Regions)
    Assert.Empty(problems d)

[<Fact>]
let ``every problem is reported, by field`` () =
    Assert.Equal<(PlanDeploy.Field * string) list>(
        [ PlanDeploy.ServicesField, "name at least one service"
          PlanDeploy.VersionField, "give a version, like 1.4.3"
          PlanDeploy.RegionsField, "choose at least one region" ],
        problems (draft " , " "" [])
    )

    Assert.Equal<(PlanDeploy.Field * string) list>(
        [ PlanDeploy.ServicesField, "unknown: nope"; PlanDeploy.VersionField, "use major.minor.patch, like 1.4.3" ],
        problems (draft "web, nope" "1.0" [ "eu-west" ])
    )

    Assert.Equal<(PlanDeploy.Field * string) list>(
        [ PlanDeploy.VersionField, "web is already on 1.4.2" ],
        problems (draft "web" "1.4.2" [ "eu-west" ])
    )

[<Fact>]
let ``a draft whose regions are all unknown is a problem, not a crash`` () =
    match PlanDeploy.check fleet { draft "web" "3.0.0" [ "mars" ] with Canary = true } with
    | Error ps -> Assert.Contains(ps, fun p -> p.Field = PlanDeploy.RegionsField)
    | Ok _ -> failwith "expected a problem"

[<Fact>]
let ``a plan rolls each service out to each region, after a canary when asked`` () =
    match PlanDeploy.check fleet { draft "WEB api" "3.0.0" [ "us-east"; "eu-west" ] with Canary = true } with
    | Ok plan ->
        Assert.Equal<string list>([ "web"; "api" ], plan.Services |> List.map (fun s -> s.Name))
        // regions in their usual order, whatever order they were chosen in
        Assert.Equal<string list>([ "eu-west"; "us-east" ], plan.Regions)
        Assert.StartsWith("canary web 3.0.0 on 1 replica in eu-west", List.head plan.Steps)
        Assert.Equal("done: 4 rollouts", List.last plan.Steps)
        Assert.Equal(2 * (1 + 2) + 2, List.length plan.Steps)
    | Error ps -> failwith (string (List.length ps) + " problems")
