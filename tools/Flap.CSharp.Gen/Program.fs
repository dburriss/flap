/// `dotnet run --project tools/Flap.CSharp.Gen [output folder]`: write the generated files of Flap.CSharp
/// (default: src/Flap.CSharp, found from the folder that holds flap.slnx).
module Flap.CSharp.Gen.Program

open System
open System.IO
open System.Text

let rec private findRoot (dir: DirectoryInfo) : string =
    if isNull dir then failwith "flap.slnx not found: run from inside the repository, or pass the output folder"
    elif File.Exists(Path.Combine(dir.FullName, "flap.slnx")) then dir.FullName
    else findRoot dir.Parent

[<EntryPoint>]
let main argv =
    let out =
        match argv with
        | [| dir |] -> dir
        | _ -> Path.Combine(findRoot (DirectoryInfo Environment.CurrentDirectory), "src", "Flap.CSharp")
    let files = Generator.files ()
    for (path, text) in files do
        let full = Path.Combine(out, path)
        Directory.CreateDirectory(Path.GetDirectoryName full) |> ignore
        let text = text.Replace("\r\n", "\n")
        File.WriteAllText(full, (if text.EndsWith "\n" then text else text + "\n"), UTF8Encoding false)
    // A generated file that is no longer generated is removed.
    for dir in [ "Generated"; "api" ] do
        let d = Path.Combine(out, dir)
        if Directory.Exists d then
            for f in Directory.GetFiles(d, "*", SearchOption.AllDirectories) do
                let rel = Path.GetRelativePath(out, f).Replace('\\', '/')
                if not (files |> List.exists (fun (p, _) -> p = rel)) then File.Delete f
    printfn "wrote %d files to %s" files.Length out
    0
