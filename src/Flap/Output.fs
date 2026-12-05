namespace Flap

open Flexi.Json
open Flexi.Yaml
open Flap.Console

/// The formats a command can print the same rows in: a terminal table, JSON, YAML, CSV, TSV or a
/// GitHub-flavoured Markdown table. Used qualified: `OutputFormat.Json`.
[<RequireQualifiedAccess>]
type OutputFormat =
    | Table
    | Json
    | Yaml
    | Csv
    | Tsv
    | Markdown

/// `--output table|json|yaml|csv|tsv|markdown` for a command that prints rows: a parser for the option and a
/// renderer that takes the same `Flap.Console.Table` in every format. Pure: data in, string out.
///
/// ```fsharp
/// let output =
///     Arg.create "output" |> Arg.short 'o' |> Arg.long "output"
///     |> Arg.possibleValues Output.names |> Arg.defaultValue "table"
///     |> Arg.typedWith Output.parser
///
/// // later: print rows in the format the user asked for
/// printfn "%s" (Output.render (Matches.get output m) width table)
/// ```
module Output =

    let private cases =
        [ "table", OutputFormat.Table
          "json", OutputFormat.Json
          "yaml", OutputFormat.Yaml
          "csv", OutputFormat.Csv
          "tsv", OutputFormat.Tsv
          "markdown", OutputFormat.Markdown ]

    /// The format names, in the order they are listed in help: `table`, `json`, `yaml`, `csv`, `tsv`, `markdown`.
    let names : string list = cases |> List.map fst

    /// Parse a format name (case-insensitive; `md` is accepted for `markdown`).
    let format (s: string) : Result<OutputFormat, string> =
        let s = s.ToLowerInvariant()
        Value.oneOf cases (if s = "md" then "markdown" else s)

    /// The format as a parser for `Arg.typedWith`, shown as `FORMAT` in help.
    let parser : ValueParser<OutputFormat> = Value.describe "FORMAT" None format

    // A float JSON cannot hold (NaN, infinity) is null, like most JSON writers.
    let private jsonValue (v: CellValue) : JsonValue =
        match v with
        | CellValue.Null -> JsonValue.Null
        | CellValue.Bool b -> JsonValue.Boolean b
        | CellValue.Int n -> JsonValue.Integer n
        | CellValue.Float f ->
            if System.Double.IsNaN f || System.Double.IsInfinity f then
                JsonValue.Null
            else
                JsonValue.Float f
        | CellValue.Text s -> JsonValue.String s

    let private yamlValue (v: CellValue) : YamlValue =
        match v with
        | CellValue.Null -> YamlValue.Null
        | CellValue.Bool b -> YamlValue.Boolean b
        | CellValue.Int n -> YamlValue.Number(decimal n)
        | CellValue.Float f ->
            // Flexi.Yaml keeps a float that a decimal holds exactly as a `Number`; a `Float` is written with a
            // `!!float` tag, which is noise for 0.25.
            let fits =
                not (System.Double.IsNaN f || System.Double.IsInfinity f)
                && abs f < 7.0e28
                && float (decimal f) = f

            if fits then YamlValue.Number(decimal f) else YamlValue.Float f
        | CellValue.Text s -> YamlValue.String s

    /// The rows of a table as a JSON array of objects, one property per column in column order. The property
    /// name is the column's `Key`, else its header; the value is the cell's raw value (or its display text
    /// with `DisplayText`).
    let toJsonWith (source: ValueSource) (table: Table) : JsonValue =
        Table.toRecords source table
        |> List.map (fun row -> JsonValue.Record(row |> List.map (fun (k, v) -> k, jsonValue v) |> Array.ofList))
        |> Array.ofList
        |> JsonValue.Array

    /// `toJsonWith RawValues`.
    let toJson (table: Table) : JsonValue = toJsonWith RawValues table

    /// The rows of a table as a YAML sequence of mappings, like `toJsonWith`.
    let toYamlWith (source: ValueSource) (table: Table) : YamlValue =
        Table.toRecords source table
        |> List.map (fun row ->
            YamlValue.Mapping(row |> List.map (fun (k, v) -> YamlValue.String k, yamlValue v) |> Array.ofList))
        |> Array.ofList
        |> YamlValue.Sequence

    /// `toYamlWith RawValues`.
    let toYaml (table: Table) : YamlValue = toYamlWith RawValues table

    /// Like `renderWith`, drawing the terminal table with a glyph set: with `GlyphSet.Ascii` the border is `+`,
    /// `-` and `|` and a cell cut to its column ends in `...` (see `Table.forGlyphs`). The glyph set only affects
    /// `OutputFormat.Table`: Markdown is ASCII already and the structured formats are data. With
    /// `GlyphSet.Unicode` it is `renderWith`. Pass `term.Glyphs`.
    let renderWithGlyphs (source: ValueSource) (glyphs: GlyphSet) (format: OutputFormat) (width: int) (table: Table) : string =
        match format with
        | OutputFormat.Table -> Table.render (Table.forGlyphs glyphs table) width
        | OutputFormat.Markdown -> Table.render (table |> Table.border Border.markdown) width
        | OutputFormat.Json -> (toJsonWith source table).ToString(true)
        | OutputFormat.Yaml -> // a bare `ToString()` is the debug display; the emitter needs the options argument
            (toYamlWith source table).ToString(YamlSaveOptions.None).TrimEnd('\n')
        | OutputFormat.Csv -> Table.toCsv source table
        | OutputFormat.Tsv -> Table.toTsv source table

    /// Render a table in the given format. `width` only matters for `OutputFormat.Table`; the other
    /// formats are not cut to a width. Structured formats use each cell's raw value (see `renderWith`). JSON
    /// is pretty-printed, and no format ends with a newline.
    let renderWith (source: ValueSource) (format: OutputFormat) (width: int) (table: Table) : string =
        renderWithGlyphs source GlyphSet.Unicode format width table

    /// `renderWith RawValues`.
    let render (format: OutputFormat) (width: int) (table: Table) : string = renderWith RawValues format width table

    /// `render` for a glyph set: `renderWithGlyphs RawValues`. `Output.renderFor term.Glyphs format width table`
    /// draws the `table` format in ASCII on a terminal that cannot show box-drawing characters.
    let renderFor (glyphs: GlyphSet) (format: OutputFormat) (width: int) (table: Table) : string =
        renderWithGlyphs RawValues glyphs format width table
