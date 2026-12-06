module Flap.Tests.SpecTests

open System.Text.Json
open Xunit
open Flap
open Flap.Tests.DocsFixture

let opts = SpecOptions.create
let parse (json: string) = JsonDocument.Parse(json).RootElement
let prop (name: string) (e: JsonElement) = e.GetProperty name
let names (e: JsonElement) = [ for x in e.EnumerateArray() -> (prop "name" x).GetString() ]
let argOf (id: string) (cmd: JsonElement) =
    [ for a in (prop "args" cmd).EnumerateArray() -> a ] |> List.find (fun a -> (prop "id" a).GetString() = id)

[<Fact>]
let ``snapshot`` () = checkSnapshot "greet.json" (Docs.spec opts (App.ofCommand app))

[<Fact>]
let ``snapshot with hidden items`` () = checkSnapshot "greet-hidden.json" (Docs.spec (opts |> SpecOptions.includeHidden) (App.ofCommand app))

[<Fact>]
let ``it is valid JSON that ends with a newline`` () =
    let json = Docs.spec opts (App.ofCommand app)
    Assert.EndsWith("\n", json)
    Assert.Equal(JsonValueKind.Object, (parse json).ValueKind)

[<Fact>]
let ``the root carries the spec version`` () =
    let root = parse (Docs.spec opts (App.ofCommand app))
    Assert.Equal(Docs.specVersion, (prop "specVersion" root).GetInt32())
    Assert.Equal(1, Docs.specVersion)
    Assert.False((prop "commands" root).EnumerateArray() |> Seq.exists (fun c -> c.TryGetProperty "specVersion" |> fst))

[<Fact>]
let ``commands nest, with aliases and without hidden ones`` () =
    let root = parse (Docs.spec opts (App.ofCommand app))
    Assert.Equal<string list>([ "send" ], names (prop "commands" root))
    let send = (prop "commands" root).[0]
    Assert.Equal<string list>([ "s" ], [ for a in (prop "aliases" send).EnumerateArray() -> a.GetString() ])
    Assert.Equal("greet send --to <ADDR> <--by-post|--by-mail> [OPTIONS]", (prop "usage" send).GetString())
    Assert.Equal<string list>([ "send"; "debug" ], names (prop "commands" (parse (Docs.spec (opts |> SpecOptions.includeHidden) (App.ofCommand app)))))

[<Fact>]
let ``args describe kind, names, value, env, default and values`` () =
    let root = parse (Docs.spec opts (App.ofCommand app))
    let name = argOf "name" root
    Assert.Equal("option", (prop "kind" name).GetString())
    Assert.Equal("n", (prop "short" name).GetString())
    Assert.Equal("name", (prop "long" name).GetString())
    Assert.Equal("NAME", (prop "valueName" name).GetString())
    Assert.True((prop "required" name).GetBoolean())
    Assert.Equal("GREET_NAME", (prop "env" name).GetString())
    let style = argOf "style" root
    Assert.Equal("plain", (prop "default" style).GetString())
    let values = prop "possibleValues" style
    Assert.Equal<string list>([ "plain"; "fancy" ], names values)
    Assert.Equal("Plain text", (prop "help" values.[0]).GetString())
    Assert.Equal("p", (prop "aliases" values.[0]).[0].GetString())
    Assert.Equal("positional", (prop "kind" (argOf "file" root)).GetString())
    Assert.Equal("flag", (prop "kind" (argOf "verbose" root)).GetString())
    Assert.True((prop "global" (argOf "verbose" root)).GetBoolean())
    Assert.True((prop "negatable" (argOf "colour" root)).GetBoolean())

[<Fact>]
let ``absent values are null and unbounded values have no maximum`` () =
    let root = parse (Docs.spec opts (App.ofCommand app))
    Assert.Equal(JsonValueKind.Null, (prop "env" (argOf "style" root)).ValueKind)
    Assert.Equal(JsonValueKind.Null, (prop "short" (argOf "style" root)).ValueKind)
    Assert.Equal(JsonValueKind.Null, (prop "version" (prop "commands" root).[0]).ValueKind)
    let unbounded = Command.create "u" |> Command.arg (Arg.create "f" |> Arg.positional 1 |> Arg.numArgs 1 100000)
    Assert.Equal(JsonValueKind.Null, (prop "maxValues" (argOf "f" (parse (Docs.spec opts (App.ofCommand unbounded))))).ValueKind)

[<Fact>]
let ``help, version, groups and examples are included`` () =
    let root = parse (Docs.spec opts (App.ofCommand app))
    let help = argOf "help" root
    Assert.True((prop "builtin" help).GetBoolean())
    Assert.Equal("help", (prop "action" help).GetString())
    let send = (prop "commands" root).[0]
    let group = (prop "groups" send).[0]
    Assert.Equal("channel", (prop "id" group).GetString())
    Assert.True((prop "required" group).GetBoolean())
    Assert.Equal<string list>([ "a"; "b" ], [ for m in (prop "members" group).EnumerateArray() -> m.GetString() ])
    Assert.Equal("greet --name Ada", (prop "command" (prop "examples" root).[0]).GetString())

[<Fact>]
let ``hidden args and values are marked when included and absent otherwise`` () =
    let plain = parse (Docs.spec opts (App.ofCommand app))
    let all = parse (Docs.spec (opts |> SpecOptions.includeHidden) (App.ofCommand app))
    Assert.False([ for a in (prop "args" plain).EnumerateArray() -> (prop "id" a).GetString() ] |> List.contains "trace")
    Assert.True((prop "hidden" (argOf "trace" all)).GetBoolean())
    Assert.Equal<string list>([ "plain"; "fancy" ], names (prop "possibleValues" (argOf "style" plain)))
    Assert.Equal<string list>([ "plain"; "fancy"; "secret" ], names (prop "possibleValues" (argOf "style" all)))

[<Fact>]
let ``strings survive a round trip through a JSON parser`` () =
    let nasty = "quote \" back\\slash\nnew\rline\ttab \u0001\u001f bell\b ff\u000c é ✓ 😀   </script> \u0000 \u007f \u2028"
    let cmd =
        Command.create "j"
        |> Command.about nasty
        |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.defaultValue nasty |> Arg.help nasty)
        |> Command.example nasty nasty
    let json = Docs.spec opts (App.ofCommand cmd)
    let root = parse json
    Assert.Equal(nasty, (prop "about" root).GetString())
    Assert.Equal(nasty, (prop "default" (argOf "x" root)).GetString())
    Assert.Equal(nasty, (prop "command" (prop "examples" root).[0]).GetString())
    // control characters never appear raw
    Assert.DoesNotContain('\u0001', json)
    Assert.Contains("\\u0001\\u001f", json)
    Assert.Contains("\\b", json)
    Assert.Contains("\\f", json)

[<Fact>]
let ``a command name with a quote and a backslash is still valid JSON`` () =
    let root = parse (Docs.spec opts (App.ofCommand (Command.create "we\"ird\\name")))
    Assert.Equal("we\"ird\\name", (prop "name" root).GetString())
