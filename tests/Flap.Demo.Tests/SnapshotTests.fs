module Flap.Demo.Tests.SnapshotTests

open System.IO
open Xunit
open Flap.Testing
open Flap.Demo.Tests.Fakes

let private snapshots = Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots"))

let private world () =
    let w = World()
    w.Files.["config.json"] <- """{"name":"flap","tags":["cli","fsharp"],"n":2.5,"ok":true}"""
    w.Files.["config.yaml"] <- "# settings\nname: flap\ntags: [cli, fsharp]\n"
    w.Files.["notes.txt"] <- "hello"
    w.Files.["notes.md"] <- "# Notes\n\nSome **bold** text, `code` and a [link](https://x.y).\n\n- one\n- two\n"
    w.Stdin <- "a: 1\n"
    w

[<Fact>]
let ``help of every command`` () = Snapshot.help snapshots Cli.defaults (world().App)

[<Fact>]
let ``what each command prints`` () =
    let cases =
        [ "welcome", []
          "theme-list", [ "theme"; "list" ]
          "theme-set", [ "theme"; "set"; "winter" ]
          "theme-set-unknown", [ "theme"; "set"; "nope" ]
          "theme-no-terminal", [ "theme" ]
          "theme-preview", [ "theme"; "preview"; "sand"; "winter" ]
          "theme-preview-no-terminal", [ "theme"; "preview" ]
          "view-json", [ "view"; "config.json" ]
          "view-json-pretty", [ "view"; "config.json"; "--pretty" ]
          "view-yaml", [ "view"; "config.yaml" ]
          "view-markdown", [ "view"; "notes.md" ]
          "view-stdin", [ "view"; "-" ]
          "view-unknown-format", [ "view"; "notes.txt" ]
          "view-missing", [ "view"; "nope.json" ] ]
    // Each case runs on a fresh world, so a `theme set` does not leak into the next case.
    let files =
        cases |> List.map (fun (name, argv) -> List.head (Snapshot.runFiles "runs" Cli.defaults (world().App) [ name, argv ]))
    Snapshot.verifyAll snapshots "runs" files
