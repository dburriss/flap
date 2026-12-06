module Flap.Tests.TranslationTests

open System.IO
open Xunit
open Flap
open Flap.Testing
open Flap.Tests.DocsFixture
open Microsoft.FSharp.Reflection

// --- completeness: every field of a translation says something of its own ---

// Sample arguments for a function field, by type; strings and list items must come back in the text.
let private sample (t: System.Type) : obj * string list =
    if t = typeof<string> then box "ARGX", [ "ARGX" ]
    elif t = typeof<int> then box 2, []
    elif t = typeof<string list> then box [ "LISTA"; "LISTB" ], [ "LISTA"; "LISTB" ]
    elif t = typeof<(string * string) list> then box [ ("PAIRN", "PAIRV") ], [ "PAIRN"; "PAIRV" ]
    elif t = typeof<string option> then box (Some "OPTR"), [ "OPTR" ]
    else failwithf "no sample for %s" t.Name

// Applies a (curried) function field to samples; returns the text and the words it must contain.
let rec private apply (f: obj) (t: System.Type) (must: string list) : string * string list =
    if FSharpType.IsFunction t then
        let arg, ret = FSharpType.GetFunctionElements t
        let a, words = sample arg
        let r = t.GetMethod("Invoke").Invoke(f, [| a |])
        apply r ret (must @ words)
    else
        (r' f), must

and private r' (o: obj) = o :?> string

// Every text field of `Messages`, including those of the nested `PluginMessages` (named `Plugin.X`): its name, its
// type and how to read it.
type private Field = { Name: string; Type: System.Type; Get: Messages -> obj }

let private fields : Field[] =
    FSharpType.GetRecordFields typeof<Messages>
    |> Array.collect (fun f ->
        if FSharpType.IsRecord f.PropertyType then
            FSharpType.GetRecordFields f.PropertyType
            |> Array.map (fun g ->
                { Name = f.Name + "." + g.Name
                  Type = g.PropertyType
                  Get = fun m -> FSharpValue.GetRecordField(FSharpValue.GetRecordField(m, f), g) })
        else
            [| { Name = f.Name; Type = f.PropertyType; Get = fun m -> FSharpValue.GetRecordField(m, f) } |])

let private render (m: Messages) (field: Field) : string * string list =
    apply (field.Get m) field.Type []

// Fields a language may leave as English because the word is the same in that language.
let private sameAsEnglish (code: string) : string list =
    match code with
    | "nl" -> [ "LabelTip"; "HeadingColon"; "SubjectArgument" ]
    | "de" -> [ "HeadingColon"; "Plugin.ColName"; "Plugin.ColVersion" ]
    | _ -> []

let private translations = Messages.all |> List.filter (fun (code, _) -> code <> "en")

[<Fact>]
let ``English, Dutch and German are shipped`` () =
    Assert.Equal<string list>([ "en"; "nl"; "de" ], Messages.names)
    Assert.Equal(1, translations |> List.filter (fun (c, _) -> c = "nl") |> List.length)

[<Fact>]
let ``every field of a translation is translated`` () =
    for code, m in translations do
        let untranslated =
            fields
            |> Array.filter (fun f ->
                let t, _ = render m f
                let e, _ = render Messages.english f
                t = e && not (List.contains f.Name (sameAsEnglish code)))
            |> Array.map (fun f -> f.Name)
        Assert.True(untranslated.Length = 0, code + ": same as English: " + String.concat ", " untranslated)

[<Fact>]
let ``every template keeps its arguments`` () =
    for code, m in Messages.all do
        let dropped =
            fields
            |> Array.choose (fun f ->
                let text, must = render m f
                let missing = must |> List.filter (fun w -> not (text.Contains w))
                if missing.IsEmpty then None else Some(f.Name + " (" + String.concat "," missing + ")"))
        Assert.True(dropped.Length = 0, code + ": drops arguments: " + String.concat "; " dropped)

[<Fact>]
let ``translations use no empty text`` () =
    for code, m in Messages.all do
        let empty = fields |> Array.filter (fun f -> (fst (render m f)).Trim() = "") |> Array.map (fun f -> f.Name)
        Assert.True(empty.Length = 0, code + ": empty: " + String.concat ", " empty)

[<Fact>]
let ``plurals follow the count`` () =
    for _, m in translations do
        Assert.NotEqual<string>(m.ErrRequired 1, m.ErrRequired 2)
    Assert.Equal(Messages.english.ErrRequired 1, Messages.english.ErrRequired 2)

// --- choosing one at the edge ---

let private envOf (vars: (string * string) list) : string -> string option =
    let m = Map.ofList vars
    fun k -> Map.tryFind k m

let private isDutch (m: Messages) = obj.ReferenceEquals(m, Messages.dutch) || m.LabelError = "fout:"

[<Fact>]
let ``tryFind reads language codes, culture names and POSIX locales`` () =
    for name in [ "nl"; "NL"; "nl-NL"; "nl_NL"; "nl_NL.UTF-8"; "nl_BE@euro"; " nl-BE " ] do
        Assert.True((Messages.tryFind name |> Option.map isDutch) = Some true, name)
    Assert.Equal("Fehler:", (Messages.tryFind "de-AT").Value.LabelError)
    Assert.Equal("error:", (Messages.tryFind "en_GB.UTF-8").Value.LabelError)
    for name in [ ""; "C"; "POSIX"; "fr"; "xx_YY"; "-"; "." ] do
        Assert.True((Messages.tryFind name).IsNone, name)

[<Fact>]
let ``fromLocale follows the POSIX order`` () =
    let pick vars = (Messages.fromLocale (envOf vars)).LabelError
    Assert.Equal("fout:", pick [ "LANG", "nl_NL.UTF-8" ])
    Assert.Equal("Fehler:", pick [ "LANG", "nl_NL.UTF-8"; "LC_ALL", "de_DE.UTF-8" ])
    Assert.Equal("Fehler:", pick [ "LANG", "nl_NL"; "LC_MESSAGES", "de_DE" ])
    Assert.Equal("fout:", pick [ "LC_MESSAGES", "nl_NL"; "LANG", "de_DE" ])
    // an empty variable is skipped, as is POSIX
    Assert.Equal("fout:", pick [ "LC_ALL", ""; "LANG", "nl_NL" ])
    // the first one set decides, even when its language has no messages
    Assert.Equal("error:", pick [ "LC_ALL", "C"; "LANG", "nl_NL" ])
    Assert.Equal("error:", pick [ "LANG", "fr_FR.UTF-8" ])
    Assert.Equal("error:", pick [])
    Assert.True((Messages.tryFromLocale (envOf [])).IsNone)

[<Fact>]
let ``the locale never reaches the pure parse`` () =
    // the process locale has no say: only the record on the command does
    let old = System.Environment.GetEnvironmentVariable "LANG"
    System.Environment.SetEnvironmentVariable("LANG", "nl_NL.UTF-8")
    try
        let c = Command.create "app"
        match Command.tryParse [ "--bogus" ] c with
        | Error e -> Assert.StartsWith("error:", ParseError.render e)
        | Ok _ -> failwith "expected an error"
    finally
        System.Environment.SetEnvironmentVariable("LANG", old)

// --- what the translations look like ---

let private snap (code: string) =
    Snapshot.options (Path.Combine(__SOURCE_DIRECTORY__, "snapshots", code))

let private errorCases =
    [ "bad-flag", [ "--bogus" ]
      "similar", [ "--nme"; "Ada" ]
      "no-name", []
      "bad-value", [ "--name"; "Ada"; "--style"; "fnacy" ]
      "conflict", [ "send"; "--by-post"; "--by-mail"; "--to"; "bob" ]
      "no-channel", [ "send"; "--to"; "bob" ] ]

[<Fact>]
let ``Dutch help and errors`` () =
    let cmd = app |> App.ofCommand |> App.messages Messages.dutch
    Snapshot.help (snap "nl") Cli.defaults cmd
    Snapshot.errors (snap "nl") Cli.defaults cmd errorCases

[<Fact>]
let ``German help and errors`` () =
    let cmd = app |> App.ofCommand |> App.messages Messages.german
    Snapshot.help (snap "de") Cli.defaults cmd
    Snapshot.errors (snap "de") Cli.defaults cmd errorCases

[<Fact>]
let ``a Dutch tip and a German deprecation warning`` () =
    let nl = app |> App.ofCommand |> App.messages Messages.dutch
    Assert.Contains("tip: er bestaat een vergelijkbaar argument: '--name'", (Cli.run Cli.defaults [ "--nme"; "Ada" ] nl).Stderr)
    let old =
        Command.create "old"
        |> Command.arg (Arg.create "x" |> Arg.long "x" |> Arg.flag |> Arg.deprecated "nicht mehr nötig")
        |> App.ofCommand
        |> App.messages Messages.german
    Assert.StartsWith("Warnung: Argument '--x' ist veraltet", (Cli.run Cli.defaults [ "--x" ] old).Stderr)
    match Cli.parse Cli.defaults [ "--x" ] old with
    | Ok m ->
        Assert.Equal(
            "Warnung: Argument '--x' ist veraltet: nicht mehr nötig",
            Matches.warnings m |> List.map (Warning.renderMessages Messages.german Flap.Console.Theme.plain) |> List.head)
    | Error _ -> failwith "expected matches"
