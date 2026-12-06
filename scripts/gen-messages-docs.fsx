// Regenerates the field table of docs/reference/messages.md from the real `Messages` records: each field with
// what the English, Dutch and German records say for sample arguments (‹1›, ‹2›, ‹3›; a count of 2). Build Flap
// first, then from the repository root:
//   dotnet build src/Flap -c Debug -f net10.0 && dotnet fsi scripts/gen-messages-docs.fsx
#r "../src/Flap/bin/Debug/net10.0/Flap.Console.dll"
#r "../src/Flap/bin/Debug/net10.0/Flap.dll"

open System
open System.IO
open Flap
open Microsoft.FSharp.Reflection

let fields = FSharpType.GetRecordFields typeof<Messages>

// Sample arguments by type, numbered by position.
let sample (t: Type) (i: int) : obj =
    let n = "‹" + string (i + 1) + "›"
    if t = typeof<string> then box n
    elif t = typeof<int> then box 2
    elif t = typeof<string list> then box [ "‹1›"; "‹2›" ]
    elif t = typeof<(string * string) list> then box [ ("‹1›", "‹2›") ]
    elif t = typeof<string option> then box (Some n)
    else failwithf "no sample for %s" t.Name

let rec apply (f: obj) (t: Type) (i: int) : string =
    if FSharpType.IsFunction t then
        let arg, ret = FSharpType.GetFunctionElements t
        apply (t.GetMethod("Invoke").Invoke(f, [| sample arg i |])) ret (i + 1)
    else
        f :?> string

let text (m: Messages) (f: Reflection.PropertyInfo) =
    apply (FSharpValue.GetRecordField(m, f)) f.PropertyType 0

let cell (s: string) = "`" + s.Replace("|", "\\|").Replace("\n", "\\n") + "`"

let sections =
    [ "Heading", "Help layout"
      "Placeholder", "Usage line"
      "Help", "Built-in flags and the `help` subcommand"
      "Note", "Notes after an argument's text"
      "Label", "Labels"
      "Err", "Parse errors"
      "Tip", "Tips"
      "Why", "Reasons the parser gives for a bad value"
      "Warn", "Deprecation warnings"
      "Subject", "What a deprecation warning is about"
      "Completion", "The `completion` subcommand"
      "Plugin", "The `plugin` management subcommand" ]

let sb = Text.StringBuilder()
for prefix, title in sections do
    let fs = fields |> Array.filter (fun f -> f.Name.StartsWith prefix)
    sb.Append("### ").Append(title).Append("\n\n| Field | English | Dutch | German |\n|---|---|---|---|\n") |> ignore
    for f in fs do
        let t (m: Messages) = cell (text m f)
        sb.Append("| `").Append(f.Name).Append("` | ").Append(t Messages.english).Append(" | ").Append(t Messages.dutch).Append(" | ").Append(t Messages.german).Append(" |\n") |> ignore
    sb.Append("\n") |> ignore

let path = "docs/reference/messages.md"
let doc = File.ReadAllText path
let start = "<!-- fields:start -->"
let stop = "<!-- fields:end -->"
let i, j = doc.IndexOf start, doc.IndexOf stop
File.WriteAllText(path, doc.Substring(0, i + start.Length) + "\n\n" + sb.ToString() + doc.Substring j)
printfn "%d fields" fields.Length
