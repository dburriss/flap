/// Surface parity: every public function of the F# modules `App`, `Command` and `Arg` has a C# twin in
/// `Flap.CSharp` (same name, PascalCase), or a documented reason why it does not.
///
/// The C# assembly is loaded by name, not referenced, so this project builds whether or not the library exists:
/// the list of missing members is the to-do list for `Flap.CSharp`.
module Flap.CSharp.Tests.SurfaceParity

open System
open System.Reflection
open Microsoft.FSharp.Core
open Xunit

/// F# module (full name) -> the static class in `Flap.CSharp` that mirrors it.
let private pairs : (string * string) list =
    [ "Flap.App", "Flap.CSharp.FlapApp"
      "Flap.Command", "Flap.CSharp.FlapCommand"
      "Flap.Arg", "Flap.CSharp.FlapArg"
      "Flap.Matches", "Flap.CSharp.FlapMatches"
      "Flap.Context", "Flap.CSharp.FlapContext"
      "Flap.HandlerError", "Flap.CSharp.FlapHandlerError"
      "Flap.Value", "Flap.CSharp.FlapValue"
      "Flap.ParseError", "Flap.CSharp.FlapParseError" ]

/// Deliberate gaps, keyed `Module.member` (the F# name) with the reason there is no C# twin.
/// Every entry is a decision: keep the reason short and honest.
let private excluded : Map<string, string> =
    let async = "F# Async has no C# counterpart; use the Task variant"
    Map [ "App.runAsync", async
          "App.runAsyncIn", async
          "App.runAsyncWith", async
          "Command.handlerAsync", async
          "Command.handlerAsyncResult", async
          "Command.middlewareAsync", async
          "Command.middlewareAsyncHere", async
          "Command.runAsync", async
          "Command.runAsyncIn", async
          "Command.runAsyncWith", async ]

let private flapAssembly = typeof<Flap.Arg>.Assembly

/// The F# module `fullName`. A module that shares its name with a type (`Arg`, `Command`, `App`) is compiled as
/// `<Name>Module`, so look for either, and check the compiler marked it as a module.
let private fsharpModule (fullName: string) : Type =
    flapAssembly.GetTypes()
    |> Array.tryFind (fun t ->
        (t.FullName = fullName || t.FullName = fullName + "Module")
        && t.GetCustomAttributes(typeof<CompilationMappingAttribute>, false)
           |> Array.exists (fun a -> (a :?> CompilationMappingAttribute).SourceConstructFlags = SourceConstructFlags.Module))
    |> function
        | Some t -> t
        | None -> failwithf "F# module %s not found in %s" fullName flapAssembly.FullName

/// Public static functions and values of a type, by name (compiler-generated members left out).
let private memberNames (t: Type) : string list =
    let flags = BindingFlags.Public ||| BindingFlags.Static ||| BindingFlags.DeclaredOnly
    let methods =
        t.GetMethods flags
        |> Array.filter (fun m -> not m.IsSpecialName && not (m.Name.Contains "@"))
        |> Array.map (fun m -> m.Name)
    let values = t.GetProperties flags |> Array.map (fun p -> p.Name)
    Array.append methods values |> Array.distinct |> Array.sort |> List.ofArray

/// `tryParse` -> `TryParse`, `global'` -> `Global`: the name a C# twin is expected to have.
let private csharpName (fsName: string) : string =
    let n = fsName.Replace("'", "")
    string (Char.ToUpperInvariant n[0]) + n.Substring 1

let private shortName (fullName: string) = fullName.Substring(fullName.LastIndexOf '.' + 1)

/// `Flap.CSharp`, if it can be loaded.
let private csharpAssembly : Result<Assembly, string> =
    try
        Ok(Assembly.Load(AssemblyName "Flap.CSharp"))
    with e ->
        Error $"assembly Flap.CSharp could not be loaded ({e.GetType().Name}): create the library, then reference it from this project"

let private csharpType (assembly: Assembly) (fullName: string) : Type option =
    assembly.GetType(fullName) |> Option.ofObj

[<Fact>]
let ``the F# modules are found and have members to mirror`` () =
    // Guards the lookup itself, so a green parity test cannot mean "compared nothing".
    for (fsName, _) in pairs do
        let members = memberNames (fsharpModule fsName)
        Assert.True(members.Length > 0, $"{fsName}: only {members.Length} public members found")

[<Fact>]
let ``every public F# function has a C# twin or a documented exclusion`` () =
    match csharpAssembly with
    | Error why -> Assert.Fail why
    | Ok assembly ->
        let missing =
            [ for (fsName, csName) in pairs do
                let fsMembers = memberNames (fsharpModule fsName)
                let twins =
                    match csharpType assembly csName with
                    | Some t -> memberNames t |> Set.ofList
                    | None -> Set.empty
                if (csharpType assembly csName).IsNone then
                    $"{csName} (the whole class)"
                for m in fsMembers do
                    let key = $"{shortName fsName}.{m}"
                    if not (twins.Contains(csharpName m)) && not (excluded.ContainsKey key) then
                        $"{key}  ->  {csName}.{csharpName m}" ]
        Assert.True(
            List.isEmpty missing,
            $"{missing.Length} F# members without a C# twin (add the twin, or add an entry to `excluded` with a reason):\n  "
            + String.Join("\n  ", missing))

[<Fact>]
let ``exclusions are not stale`` () =
    let stale =
        [ for KeyValue(key, _) in excluded do
            let parts = key.Split '.'
            let fsName, name = pairs |> List.find (fun (n, _) -> shortName n = parts[0]) |> fst, parts[1]
            let existsInFs = memberNames (fsharpModule fsName) |> List.contains name
            let hasTwin =
                match csharpAssembly with
                | Ok assembly ->
                    let csName = pairs |> List.find (fun (n, _) -> n = fsName) |> snd
                    match csharpType assembly csName with
                    | Some t -> memberNames t |> List.contains (csharpName name)
                    | None -> false
                | Error _ -> false
            if not existsInFs then $"{key}: no longer in the F# module"
            elif hasTwin then $"{key}: now has a C# twin" ]
    Assert.True(List.isEmpty stale, "Stale exclusions:\n  " + String.Join("\n  ", stale))
