module Flap.Tests.DefaultTests

open System
open Xunit
open Flap

let private parseWith env argv cmd =
    match Command.tryParseWith env argv cmd with
    | Ok m -> m
    | Error e -> failwith (ParseError.render e)

let private noEnv (_: string) : string option = None

let private help cmd =
    match Command.tryParse [ "--help" ] cmd with
    | Error(DisplayHelpText t) -> t
    | _ -> failwith "expected help"

// --- defaultTyped ---

[<Fact>]
let ``defaultTyped formats a typed value for the parser and for help`` () =
    let timeout =
        Arg.create "timeout" |> Arg.long "timeout" |> Arg.defaultTyped (fun (t: TimeSpan) -> string t.TotalSeconds + "s") (TimeSpan.FromSeconds 30.0)
        |> Arg.typedWith Value.Described.duration
    let cmd = Command.create "app" |> Command.argKey timeout
    Assert.Empty(Command.check cmd)
    let m = parseWith noEnv [] cmd
    Assert.Equal(TimeSpan.FromSeconds 30.0, Matches.get timeout m)
    Assert.Equal(Some DefaultValue, Matches.valueSource "timeout" m)
    Assert.Contains("[default: 30s]", help cmd)

[<Fact>]
let ``defaultTyped is overridden by the command line and by env`` () =
    let port = Arg.create "port" |> Arg.long "port" |> Arg.env "APP_PORT" |> Arg.defaultTyped string 8080 |> Arg.typed Value.int
    let cmd = Command.create "app" |> Command.argKey port
    Assert.Equal(9, Matches.get port (parseWith noEnv [ "--port"; "9" ] cmd))
    let m = parseWith (fun n -> if n = "APP_PORT" then Some "7" else None) [] cmd
    Assert.Equal(7, Matches.get port m)
    Assert.Equal(Some EnvVar, Matches.valueSource "port" m)

[<Fact>]
let ``check rejects a typed default the parser does not accept`` () =
    let port = Arg.create "port" |> Arg.long "port" |> Arg.defaultTyped string 0 |> Arg.typed (Value.int |> Value.range 1 65535)
    let problems = Command.check (Command.create "app" |> Command.argKey port)
    Assert.Contains("default '0' for arg 'port' is invalid: must be between 1 and 65535", String.concat "\n" problems)

[<Fact>]
let ``defaultTyped uses the culture invariant text you format`` () =
    let rate = Arg.create "rate" |> Arg.long "rate" |> Arg.defaultTyped string 1.5M |> Arg.typed Value.decimal
    for c in ValueTests.cultures do
        ValueTests.withCulture c (fun () ->
            let m = parseWith noEnv [] (Command.create "app" |> Command.argKey rate)
            Assert.Equal(1.5M, Matches.get rate m))

// --- defaultWith ---

[<Fact>]
let ``defaultWith is computed at parse time`` () =
    let mutable cwd = "/work/a"
    let dir = Arg.create "dir" |> Arg.long "dir" |> Arg.defaultWith (fun () -> cwd) |> Arg.typedWith Value.Described.dir
    let cmd = Command.create "app" |> Command.argKey dir
    Assert.Equal("/work/a", Matches.get dir (parseWith noEnv [] cmd))
    cwd <- "/work/b"
    let m = parseWith noEnv [] cmd
    Assert.Equal("/work/b", Matches.get dir m)
    Assert.Equal(Some DefaultValue, Matches.valueSource "dir" m)
    Assert.Equal("/x", Matches.get dir (parseWith noEnv [ "--dir"; "/x" ] cmd))

[<Fact>]
let ``defaultWith is only called for the definition check and when no value is given`` () =
    let mutable calls = 0
    let a = Arg.create "name" |> Arg.long "name" |> Arg.defaultWith (fun () -> calls <- calls + 1; "d")
    let cmd = Command.create "app" |> Command.arg a
    // tryParse checks the definition first, which shows the default once
    Assert.Equal("x", Matches.getString "name" (parseWith noEnv [ "--name"; "x" ] cmd))
    Assert.Equal(1, calls)
    Assert.Equal("d", Matches.getString "name" (parseWith noEnv [] cmd))
    Assert.Equal(3, calls)

[<Fact>]
let ``help shows the computed default and hideDefaultValue hides it`` () =
    let a = Arg.create "dir" |> Arg.long "dir" |> Arg.defaultWith (fun () -> "/here")
    Assert.Contains("[default: /here]", help (Command.create "app" |> Command.arg a))
    Assert.DoesNotContain("[default:", help (Command.create "app" |> Command.arg (a |> Arg.hideDefaultValue)))

[<Fact>]
let ``docs and the spec show the computed default`` () =
    let a = Arg.create "dir" |> Arg.long "dir" |> Arg.defaultWith (fun () -> "/here")
    let cmd = Command.create "app" |> Command.arg a
    Assert.Contains("\"default\":\"/here\"", (Docs.spec (SpecOptions.create) (App.ofCommand cmd)).Replace(" ", ""))
    Assert.Contains("/here", Docs.markdown (MarkdownOptions.create) (App.ofCommand cmd))

[<Fact>]
let ``a computed default goes through possible values and the parser`` () =
    let bad = Arg.create "n" |> Arg.long "n" |> Arg.defaultWith (fun () -> "abc") |> Arg.typed Value.int
    let cmd = Command.create "app" |> Command.argKey bad
    Assert.Contains("default 'abc' for arg 'n' is invalid: not a valid integer", String.concat "\n" (Command.check cmd))
    let oneOf = Arg.create "m" |> Arg.long "m" |> Arg.possibleValues [ "a"; "b" ] |> Arg.defaultWith (fun () -> "c")
    Assert.Contains("default 'c' for arg 'm' is not one of: a, b", String.concat "\n" (Command.check (Command.create "app" |> Command.arg oneOf)))

[<Fact>]
let ``a computed default can come from a lookup you pass in`` () =
    let home = ref (Some "/home/me")
    let a = Arg.create "cfg" |> Arg.long "cfg" |> Arg.defaultWith (fun () -> (home.Value |> Option.defaultValue ".") + "/.apprc")
    let m = parseWith noEnv [] (Command.create "app" |> Command.arg a)
    Assert.Equal("/home/me/.apprc", Matches.getString "cfg" m)

[<Fact>]
let ``check rejects defaultWith with defaultValue, and with required`` () =
    let both = Arg.create "a" |> Arg.long "a" |> Arg.defaultValue "x" |> Arg.defaultWith (fun () -> "y")
    Assert.Contains("has both defaultValue and defaultWith", String.concat "\n" (Command.check (Command.create "app" |> Command.arg both)))
    let req = Arg.create "a" |> Arg.long "a" |> Arg.required |> Arg.defaultWith (fun () -> "y")
    Assert.Contains("is required and has a default value", String.concat "\n" (Command.check (Command.create "app" |> Command.arg req)))

[<Fact>]
let ``defaultOf and hasDefault`` () =
    let plain = Arg.create "a"
    Assert.Equal(None, Arg.defaultOf plain)
    Assert.False(Arg.hasDefault plain)
    Assert.Equal(Some "x", Arg.defaultOf (plain |> Arg.defaultValue "x"))
    let lazy' = plain |> Arg.defaultWith (fun () -> failwith "not called by hasDefault")
    Assert.True(Arg.hasDefault lazy')

[<Fact>]
let ``defaultValueIf still wins over a computed default`` () =
    let mode = Arg.create "mode" |> Arg.long "mode"
    let out = Arg.create "out" |> Arg.long "out" |> Arg.defaultWith (fun () -> "plain") |> Arg.defaultValueIf "mode" "x" "special"
    let cmd = Command.create "app" |> Command.arg mode |> Command.arg out
    Assert.Equal("special", Matches.getString "out" (parseWith noEnv [ "--mode"; "x" ] cmd))
    Assert.Equal("plain", Matches.getString "out" (parseWith noEnv [] cmd))
