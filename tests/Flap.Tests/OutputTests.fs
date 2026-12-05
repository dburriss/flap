module Flap.Tests.OutputTests

open Xunit
open Flap
open Flap.Console
open Flexi.Json
open Flexi.Yaml

let private join (ls: string list) = String.concat "\n" ls

let private sized =
    Table.empty
    |> Table.column "Name"
    |> Table.column "Size (MB)"
    |> Table.column "Ok"
    |> Table.key 1 "size_mb"
    |> Table.alignAs 1 Right
    |> Table.rowOf [ Cell.text "a"; Cell.int 1536L |> Cell.withDisplay "1.5 KiB"; Cell.bool true ]
    |> Table.rowOf [ Cell.text "b"; Cell.float 0.25; Cell.missing "-" ]

// ---- the --output option ----------------------------------------------------------------------------

[<Fact>]
let ``the format parser accepts every name, any case, and md`` () =
    Assert.Equal<string list>([ "table"; "json"; "yaml"; "csv"; "tsv"; "markdown" ], Output.names)
    Assert.Equal(Ok OutputFormat.Json, Output.format "json")
    Assert.Equal(Ok OutputFormat.Yaml, Output.format "YAML")
    Assert.Equal(Ok OutputFormat.Markdown, Output.format "md")
    Assert.Equal(Ok OutputFormat.Table, Output.format "table")

[<Fact>]
let ``an unknown format lists the choices`` () =
    Assert.Equal(Error "expected one of: table, json, yaml, csv, tsv, markdown", Output.format "xml")

[<Fact>]
let ``output works as an argument`` () =
    let output =
        Arg.create "output"
        |> Arg.long "output"
        |> Arg.possibleValues Output.names
        |> Arg.defaultValue "table"
        |> Arg.typedWith Output.parser

    let cmd = Command.create "app" |> Command.argKey output

    match Command.tryParse [ "--output"; "json" ] cmd with
    | Ok m -> Assert.Equal(OutputFormat.Json, Matches.get output m)
    | Error _ -> failwith "should parse"

    match Command.tryParse [] cmd with
    | Ok m -> Assert.Equal(OutputFormat.Table, Matches.get output m)
    | Error _ -> failwith "should parse"

// ---- JSON -------------------------------------------------------------------------------------------

[<Fact>]
let ``json is an array of objects with keys, raw values and nulls`` () =
    let expected =
        join
            [ "["
              "  {"
              "    \"Name\": \"a\","
              "    \"size_mb\": 1536,"
              "    \"Ok\": true"
              "  },"
              "  {"
              "    \"Name\": \"b\","
              "    \"size_mb\": 0.25,"
              "    \"Ok\": null"
              "  }"
              "]" ]

    Assert.Equal(expected, Output.render OutputFormat.Json 80 sized)

[<Fact>]
let ``json can use the display text`` () =
    let out = Output.renderWith DisplayText OutputFormat.Json 80 sized
    Assert.Contains("\"size_mb\": \"1.5 KiB\"", out)

[<Fact>]
let ``json escapes text and round-trips through the parser`` () =
    let t =
        Table.empty
        |> Table.column "q"
        |> Table.row [ "say \"hi\"\n\ttab \\ back" ]
        |> Table.row [ "snowman ☃ and \u0001" ]

    let json = Output.render OutputFormat.Json 80 t
    let parsed = JsonValue.Parse json

    match parsed with
    | JsonValue.Array [| JsonValue.Record [| "q", JsonValue.String a |]; JsonValue.Record [| "q", JsonValue.String b |] |] ->
        Assert.Equal("say \"hi\"\n\ttab \\ back", a)
        Assert.Equal("snowman ☃ and \u0001", b)
    | other -> failwith $"unexpected shape: {other}"

[<Fact>]
let ``json of non-finite floats is null and an empty table is an empty array`` () =
    let t = Table.empty |> Table.column "x" |> Table.rowOf [ Cell.float nan ] |> Table.rowOf [ Cell.float infinity ]
    Assert.Equal(JsonValue.Parse "[{\"x\":null},{\"x\":null}]", Output.toJson t)
    Assert.Equal("[]", Output.render OutputFormat.Json 80 (Table.empty |> Table.column "A"))

// ---- YAML -------------------------------------------------------------------------------------------

[<Fact>]
let ``yaml is a sequence of mappings`` () =
    let expected =
        join
            [ "-"
              "  Name: a"
              "  size_mb: 1536"
              "  Ok: true"
              "-"
              "  Name: b"
              "  size_mb: 0.25"
              "  Ok: null" ]

    let out = Output.render OutputFormat.Yaml 80 sized
    Assert.Equal(expected, out)
    // and it is the same data when read back
    Assert.Equal(Output.toYaml sized, YamlValue.Parse out)

[<Fact>]
let ``yaml quotes text that would read back as another type`` () =
    let values = [ "yes"; "007"; "true"; "null"; "1e3"; "a: b"; "- x"; "# c"; ""; " lead"; "2024-01-01"; "~" ]

    let t =
        values |> List.fold (fun acc v -> acc |> Table.row [ v ]) (Table.empty |> Table.column "v")

    let yaml = Output.render OutputFormat.Yaml 80 t

    // every text value comes back as the same string, not a number, boolean, null or timestamp
    match YamlValue.Parse yaml with
    | YamlValue.Sequence items ->
        let back =
            items
            |> Array.map (fun item ->
                match item with
                | YamlValue.Mapping [| _, YamlValue.String s |] -> s
                | other -> failwith $"{other} is not a string")
            |> List.ofArray

        Assert.Equal<string list>(values, back)
    | other -> failwith $"unexpected shape: {other}"

[<Fact>]
let ``yaml of an empty table is an empty sequence`` () =
    Assert.Equal("[]", Output.render OutputFormat.Yaml 80 (Table.empty |> Table.column "A"))

// ---- the other formats ------------------------------------------------------------------------------

[<Fact>]
let ``csv, tsv and markdown`` () =
    Assert.Equal(join [ "Name,size_mb,Ok"; "a,1536,true"; "b,0.25," ], Output.render OutputFormat.Csv 80 sized)
    Assert.Equal(join [ "Name\tsize_mb\tOk"; "a\t1536\ttrue"; "b\t0.25\t" ], Output.render OutputFormat.Tsv 80 sized)

    let md =
        join
            [ "| Name | Size (MB) | Ok   |"
              "| :--- | --------: | :--- |"
              "| a    |   1.5 KiB | true |"
              "| b    |      0.25 | -    |" ]

    Assert.Equal(md, Output.render OutputFormat.Markdown 80 sized)

[<Fact>]
let ``table is the terminal table and only it depends on the width`` () =
    Assert.Equal(Table.render sized 12, Output.render OutputFormat.Table 12 sized)
    Assert.Equal(Output.render OutputFormat.Csv 80 sized, Output.render OutputFormat.Csv 5 sized)
    Assert.Equal(Output.render OutputFormat.Json 80 sized, Output.render OutputFormat.Json 5 sized)
    Assert.Equal(Output.render OutputFormat.Markdown 80 sized, Output.render OutputFormat.Markdown 5 sized)

[<Fact>]
let ``no format ends with a newline`` () =
    for f in [ OutputFormat.Table; OutputFormat.Json; OutputFormat.Yaml; OutputFormat.Csv; OutputFormat.Tsv; OutputFormat.Markdown ] do
        Assert.False((Output.render f 80 sized).EndsWith "\n", $"{f}")

// ---- glyph sets -------------------------------------------------------------------------------------

let private wide =
    Table.empty
    |> Table.column "Name"
    |> Table.column "Note"
    |> Table.rowOf [ Cell.text "Ada"; Cell.text "a long note that does not fit in a narrow table" ]

let private sevenBit (s: string) = s |> Seq.forall (fun c -> int c < 128)

[<Fact>]
let ``renderFor with Unicode glyphs is render for every format`` () =
    for f in [ OutputFormat.Table; OutputFormat.Json; OutputFormat.Yaml; OutputFormat.Csv; OutputFormat.Tsv; OutputFormat.Markdown ] do
        Assert.Equal(Output.render f 40 sized, Output.renderFor GlyphSet.Unicode f 40 sized)
        Assert.Equal(Output.renderWith RawValues f 40 sized, Output.renderWithGlyphs RawValues GlyphSet.Unicode f 40 sized)

[<Fact>]
let ``renderFor with ASCII glyphs draws the table with plain borders`` () =
    let out = Output.renderFor GlyphSet.Ascii OutputFormat.Table 80 sized
    Assert.True(sevenBit out)
    Assert.StartsWith("+", out)
    Assert.Contains("| Name", out)
    Assert.Equal(Output.render OutputFormat.Table 80 (sized |> Table.border Ascii), out)

[<Fact>]
let ``renderFor with ASCII glyphs ends a cut cell with three dots`` () =
    let out = Output.renderFor GlyphSet.Ascii OutputFormat.Table 30 wide
    Assert.True(sevenBit out)
    Assert.Contains("...", out)
    Assert.DoesNotContain("…", out)

    for l in out.Split('\n') do
        Assert.True(Width.display l <= 30)

    Assert.Contains("…", Output.render OutputFormat.Table 30 wide)

[<Fact>]
let ``the glyph set does not change the other formats`` () =
    for f in [ OutputFormat.Json; OutputFormat.Yaml; OutputFormat.Csv; OutputFormat.Tsv; OutputFormat.Markdown ] do
        Assert.Equal(Output.render f 80 sized, Output.renderFor GlyphSet.Ascii f 80 sized)

[<Fact>]
let ``renderWithGlyphs uses the display text or the raw value as renderWith does`` () =
    Assert.Contains("1.5 KiB", Output.renderWithGlyphs RawValues GlyphSet.Ascii OutputFormat.Table 80 sized)
    Assert.Contains("1536", Output.renderWithGlyphs RawValues GlyphSet.Ascii OutputFormat.Csv 80 sized)
