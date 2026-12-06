module Flap.Tests.ConfigHelpTests

open Xunit
open Flap

let private app =
    Command.create "app"
    |> Command.arg (Arg.create "verbose" |> Arg.long "verbose" |> Arg.action Count |> Arg.global')
    |> Command.arg (Arg.create "port" |> Arg.long "port" |> Arg.configKey "server.port")
    |> Command.arg (Arg.create "secret" |> Arg.long "secret" |> Arg.noConfig)
    |> Command.arg (Arg.create "quiet" |> Arg.long "quiet" |> Arg.action SetTrue |> Arg.hideConfigKey)
    |> Command.arg (Arg.create "file" |> Arg.positional 1)
    |> Command.subcommand (
        Command.create "remote"
        |> Command.subcommand (Command.create "add" |> Command.arg (Arg.create "url" |> Arg.long "url" |> Arg.env "URL"))
    )

let private help cmd args =
    match Command.tryParse args cmd with
    | Error(DisplayHelpText t) -> t
    | _ -> failwith "expected help"

[<Fact>]
let ``help is unchanged without showConfigKeys`` () =
    Assert.DoesNotContain("[config:", help app [ "--help" ])

[<Fact>]
let ``showConfigKeys adds the key next to env`` () =
    let h = help (app |> Command.showConfigKeys) [ "--help" ]
    Assert.Contains("[config: server.port]", h)
    Assert.Contains("[config: verbose]", h)

[<Fact>]
let ``args that are not read from config show nothing`` () =
    let h = help (app |> Command.showConfigKeys) [ "--help" ]
    let line (needle: string) = h.Split('\n') |> Array.find (fun l -> l.Contains needle)
    Assert.DoesNotContain("[config:", line "--secret")
    Assert.DoesNotContain("[config:", line "--quiet")
    Assert.DoesNotContain("[config:", line "<FILE>")

[<Fact>]
let ``a subcommand arg shows its section key and an inherited global the root key`` () =
    let h = help (app |> Command.showConfigKeys) [ "remote"; "add"; "--help" ]
    let line (needle: string) = h.Split('\n') |> Array.find (fun l -> l.Contains needle)
    Assert.Contains("[env: URL] [config: remote.add.url]", line "--url")
    Assert.Contains("[config: verbose]", line "--verbose")

[<Fact>]
let ``the help model, man pages, markdown and spec carry the key`` () =
    let cmd = app |> Command.showConfigKeys
    let page = Help.page Messages.english true "app" cmd []
    let port = page.Args |> List.collect (fun g -> g.Items) |> List.find (fun a -> a.Id = "port")
    Assert.Equal(Some "server.port", port.Config)
    Assert.Contains("server.port", Docs.man (ManOptions.create "2026-12-04") (App.ofCommand cmd))
    Assert.Contains("server.port", Docs.markdown MarkdownOptions.create (App.ofCommand cmd))
    Assert.Contains("\"config\":\"server.port\"", (Docs.spec (SpecOptions.create) (App.ofCommand cmd)).Replace(" ", ""))
    Assert.DoesNotContain("\"config\"", (Docs.spec (SpecOptions.create) (App.ofCommand app)).Replace(" ", ""))

[<Fact>]
let ``the key shown is the key that is read`` () =
    let cmd = app |> Command.showConfigKeys
    match Command.tryParseIn (inputOf (fun _ -> None) (Config.ofList "f" [ "server.port", [ "81" ]; "remote.add.url", [ "u" ] ])) [ "remote"; "add" ] cmd with
    | Ok m ->
        Assert.Equal(Some "81", Matches.tryString "port" m)
        let _, r = m.Sub.Value
        let _, add = r.Sub.Value
        Assert.Equal(Some "u", Matches.tryString "url" add)
    | Error e -> failwith (ParseError.render e)
