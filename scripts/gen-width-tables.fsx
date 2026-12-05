// Generates src/Flap.Console/WidthData.fs: compact range tables for display width and grapheme clusters,
// from the Unicode Character Database. The generated file is committed, so builds never need the network.
//
//   dotnet fsi scripts/gen-width-tables.fsx              downloads the data files into scripts/.unicode-cache/
//   dotnet fsi scripts/gen-width-tables.fsx --from DIR   uses data files already in DIR (flat, see below)
//
// To move to another Unicode version change `unicodeVersion` and rerun.
//
// Inputs (all from https://www.unicode.org/Public/<version>/ucd/):
//   EastAsianWidth.txt                  Wide / Fullwidth (2 columns) and Ambiguous
//   emoji/emoji-data.txt                Emoji_Presentation, Extended_Pictographic
//   emoji/emoji-variation-sequences.txt which bases VS15/VS16 apply to
//   auxiliary/GraphemeBreakProperty.txt Grapheme_Cluster_Break (UAX #29)
//   DerivedCoreProperties.txt           Indic_Conjunct_Break (UAX #29 rule GB9c)
//   extracted/DerivedGeneralCategory.txt Mn, Me, Cf: zero-width characters
open System
open System.IO
open System.Net.Http
open System.Text

let unicodeVersion = "17.0.0"

let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, ".."))
let args = fsi.CommandLineArgs |> Array.skip 1

let cacheDir =
    match Array.tryFindIndex ((=) "--from") args with
    | Some i when i + 1 < args.Length -> args.[i + 1]
    | _ -> Path.Combine(__SOURCE_DIRECTORY__, ".unicode-cache")

let files =
    [ "EastAsianWidth.txt", "EastAsianWidth.txt"
      "emoji-data.txt", "emoji/emoji-data.txt"
      "emoji-variation-sequences.txt", "emoji/emoji-variation-sequences.txt"
      "GraphemeBreakProperty.txt", "auxiliary/GraphemeBreakProperty.txt"
      "DerivedCoreProperties.txt", "DerivedCoreProperties.txt"
      "DerivedGeneralCategory.txt", "extracted/DerivedGeneralCategory.txt" ]

Directory.CreateDirectory cacheDir |> ignore

let fetch (local: string, remote: string) =
    let path = Path.Combine(cacheDir, local)

    if not (File.Exists path) then
        let url = sprintf "https://www.unicode.org/Public/%s/ucd/%s" unicodeVersion remote
        printfn "downloading %s" url
        use http = new HttpClient()
        File.WriteAllText(path, http.GetStringAsync(url).Result)

    let text = File.ReadAllText path
    let stem = Path.GetFileNameWithoutExtension local
    // The header names the version: `# EastAsianWidth-17.0.0.txt`, or `# Version: 17.0` for the emoji files.
    let header = String.Join("\n", text.Split('\n') |> Array.truncate 12)
    let majorMinor = String.Join(".", unicodeVersion.Split('.') |> Array.truncate 2)

    if not (header.Contains unicodeVersion || header.Contains("Version: " + majorMinor)) then
        failwithf "%s does not say it is Unicode %s" local unicodeVersion

    ignore stem
    local, text

let data = files |> List.map fetch |> dict

/// (lo, hi, property) for every data line `XXXX[..YYYY] ; prop # comment`.
let parse (file: string) : (int * int * string) list =
    [ for line in data.[file].Split('\n') do
          let line = (match line.IndexOf '#' with -1 -> line | i -> line.Substring(0, i)).Trim()

          if line <> "" then
              let parts = line.Split(';') |> Array.map (fun p -> p.Trim())
              let range = parts.[0].Split([| ".." |], StringSplitOptions.None)
              let lo = Convert.ToInt32(range.[0].Split(' ').[0], 16)
              let hi = if range.Length > 1 then Convert.ToInt32(range.[1], 16) else lo
              yield lo, hi, String.Join(";", parts |> Array.skip 1) ]

/// Sorts and merges touching ranges that carry the same class.
let merge (xs: (int * int * int) list) =
    xs
    |> List.sortBy (fun (lo, _, _) -> lo)
    |> List.fold
        (fun acc (lo, hi, c) ->
            match acc with
            | (plo, phi, pc) :: rest when pc = c && lo <= phi + 1 -> (plo, max phi hi, pc) :: rest
            | _ -> (lo, hi, c) :: acc)
        []
    |> List.rev

let pairs (xs: (int * int) list) = xs |> List.map (fun (a, b) -> a, b, 0) |> merge

let sb = StringBuilder()
let line (s: string) = sb.AppendLine s |> ignore

let emit (name: string) (doc: string) (stride: int) (xs: (int * int * int) list) =
    line ""
    line (sprintf "    /// %s" doc)
    line (sprintf "    let %s: int[] =" name)
    line "        [|"

    for (lo, hi, c) in xs do
        if stride = 3 then line (sprintf "            0x%X; 0x%X; %d" lo hi c)
        else line (sprintf "            0x%X; 0x%X" lo hi)

    line "        |]"

// Grapheme_Cluster_Break values, in the order the numbers in the table mean.
let gcbNames =
    [ "CR"; "LF"; "Control"; "Extend"; "ZWJ"; "Regional_Indicator"; "Prepend"; "SpacingMark"; "L"; "V"; "T"; "LV"; "LVT" ]

let gcb =
    parse "GraphemeBreakProperty.txt"
    |> List.choose (fun (lo, hi, p) ->
        gcbNames |> List.tryFindIndex ((=) p) |> Option.map (fun i -> lo, hi, i + 1))
    |> merge

let incbNames = [ "Linker"; "Consonant"; "Extend" ]

let incb =
    parse "DerivedCoreProperties.txt"
    |> List.choose (fun (lo, hi, p) ->
        match p.Split(';') with
        | [| "InCB"; v |] -> incbNames |> List.tryFindIndex ((=) v) |> Option.map (fun i -> lo, hi, i + 1)
        | _ -> None)
    |> merge

let eaw name =
    parse "EastAsianWidth.txt"
    |> List.choose (fun (lo, hi, p) -> if p = name then Some(lo, hi) else None)

let wide =
    pairs (
        eaw "W" @ eaw "F"
    )

let ambiguous = pairs (eaw "A")

let emojiProp name =
    parse "emoji-data.txt" |> List.choose (fun (lo, hi, p) -> if p = name then Some(lo, hi) else None)

let extPict = pairs (emojiProp "Extended_Pictographic")
let emojiPresentation = pairs (emojiProp "Emoji_Presentation")

// Bases that have an emoji-style (VS16) and text-style (VS15) sequence.
let variationBases =
    parse "emoji-variation-sequences.txt"
    |> List.choose (fun (lo, _, p) -> if p.StartsWith "emoji style" then Some(lo, lo) else None)
    |> pairs

// Zero-width: nonspacing and enclosing marks, and format characters, except the soft hyphen (terminals draw
// it one column wide) and the Arabic/Syriac prepended format characters (also one column, as in wcwidth).
let zeroExcluded =
    set [ 0xAD; 0x600; 0x601; 0x602; 0x603; 0x604; 0x605; 0x6DD; 0x70F; 0x890; 0x891; 0x8E2; 0x110BD; 0x110CD ]

let zero =
    parse "DerivedGeneralCategory.txt"
    |> List.filter (fun (_, _, p) -> p = "Mn" || p = "Me" || p = "Cf")
    |> List.collect (fun (lo, hi, _) -> [ for cp in lo..hi do if not (zeroExcluded.Contains cp) then yield cp ])
    |> List.map (fun cp -> cp, cp)
    |> pairs

line "// <auto-generated>"
line (sprintf "// Generated by scripts/gen-width-tables.fsx from the Unicode Character Database %s." unicodeVersion)
line "// Do not edit by hand: change the script and run `dotnet fsi scripts/gen-width-tables.fsx`."
line "// </auto-generated>"
line "namespace Flap.Console"
line ""
line "/// Range tables behind `Width`: sorted, non-overlapping, flat `int[]`s searched by binary search. A table"
line "/// with a class is `lo, hi, class` triples, one without is `lo, hi` pairs."
line "module internal WidthData ="
line ""
line (sprintf "    /// The Unicode version these tables were generated from.")
line (sprintf "    [<Literal>]")
line (sprintf "    let UnicodeVersion = \"%s\"" unicodeVersion)

emit
    "gcb"
    "Grapheme_Cluster_Break (UAX #29) as triples: 1 CR, 2 LF, 3 Control, 4 Extend, 5 ZWJ, 6 Regional_Indicator, 7 Prepend, 8 SpacingMark, 9 L, 10 V, 11 T, 12 LV, 13 LVT."
    3
    gcb

emit "incb" "Indic_Conjunct_Break (UAX #29 GB9c) as triples: 1 Linker, 2 Consonant, 3 Extend." 3 incb
emit "extPict" "Extended_Pictographic." 2 extPict
emit "emojiPresentation" "Emoji_Presentation: drawn as emoji (two columns) without a variation selector." 2 emojiPresentation
emit "variationBases" "Characters with a text (VS15) and an emoji (VS16) variation sequence." 2 variationBases
emit "wide" "East Asian Width Wide or Fullwidth: two columns." 2 wide
emit "ambiguous" "East Asian Width Ambiguous: one column, or two when `Width.ambiguousWide` is set." 2 ambiguous
emit "zero" "Zero-width: nonspacing and enclosing marks and format characters." 2 zero

let out = Path.Combine(root, "src", "Flap.Console", "WidthData.fs")
File.WriteAllText(out, sb.ToString().Replace("\r\n", "\n"))

printfn
    "wrote %s (gcb %d, incb %d, extPict %d, emojiPresentation %d, variationBases %d, wide %d, ambiguous %d, zero %d)"
    out
    gcb.Length
    incb.Length
    extPict.Length
    emojiPresentation.Length
    variationBases.Length
    wide.Length
    ambiguous.Length
    zero.Length
