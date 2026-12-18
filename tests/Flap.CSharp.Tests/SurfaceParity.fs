/// Surface parity: every public function of the F# modules of Flap and Flap.Console has a C# twin in
/// `Flap.CSharp` (same name, PascalCase), or a documented reason why it does not. The modules of Flap are listed;
/// those of Flap.Console are found in the assembly, so a new module that is not mirrored fails the test.
///
/// The C# assembly is loaded by name, not referenced, so this project builds whether or not the library exists:
/// the list of missing members is the to-do list for `Flap.CSharp`.
module Flap.CSharp.Tests.SurfaceParity

open System
open System.Reflection
open Microsoft.FSharp.Core
open Xunit

let private flapAssembly = typeof<Flap.Arg>.Assembly
let private consoleAssembly = typeof<Flap.Console.Style>.Assembly

/// Whether the compiler marked a type as an F# module.
let private isModule (t: Type) =
    t.GetCustomAttributes(typeof<CompilationMappingAttribute>, false)
    |> Array.exists (fun a -> (a :?> CompilationMappingAttribute).SourceConstructFlags = SourceConstructFlags.Module)

/// The F# name of a module: a module that shares its name with a type is compiled as `<Name>Module`. A module
/// inside another is `Outer.Inner` (`Ask.Text`).
let rec private fsName (t: Type) =
    let own = if t.Name.EndsWith "Module" && t.Name <> "Module" then t.Name.Substring(0, t.Name.Length - 6) else t.Name
    if t.IsNested then fsName t.DeclaringType + "." + own else own

/// The name of the static class in `Flap.CSharp` that mirrors a module of Flap.Console: `Console` and the F# names
/// joined (`Ask.Text` is `ConsoleAskText`). `Color` is `Colour`, because `ConsoleColor` is a type of `System`.
let private consoleClass (t: Type) =
    "Flap.CSharp.Console" + (fsName t).Replace(".", "").Replace("Color", "Colour")

/// Modules of Flap.Console that are not mirrored yet, by F# name, with the reason. Phase 2 of the Flap.Console
/// wrappers removes each of these as it is mirrored; none should be left.
let private notMirrored : Map<string, string> =
    let phase2 = "interactive module: mirrored in phase 2 of the Flap.Console wrappers"
    Map [ "Terminal", phase2
          "TerminalInput", phase2
          "Recording", phase2
          "Ask", phase2
          "Ask.Text", phase2
          "Ask.Confirm", phase2
          "Ask.Toggle", phase2
          "Ask.Password", phase2
          "Ask.Select", phase2
          "Ask.MultiSelect", phase2
          "Ask.Editor", phase2
          "Driver", phase2 ]

/// The mirrored modules: the module type, and the static class in `Flap.CSharp` that mirrors it.
let private pairs : (Type * string) list =
    let flapModule (name: string) =
        flapAssembly.GetTypes()
        |> Array.tryFind (fun t -> (t.FullName = name || t.FullName = name + "Module") && isModule t)
        |> function
            | Some t -> t
            | None -> failwithf "F# module %s not found in %s" name flapAssembly.FullName
    [ for n in [ "App"; "Command"; "Arg"; "Matches"; "Context"; "HandlerError"; "Value"; "ParseError" ] do
        yield flapModule ("Flap." + n), "Flap.CSharp.Flap" + n
      for t in consoleAssembly.GetTypes() do
        if (t.IsPublic || t.IsNestedPublic) && isModule t && not (notMirrored.ContainsKey(fsName t)) then
            yield t, consoleClass t ]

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
    Assert.True(pairs.Length > 50, $"only {pairs.Length} modules found")
    for (t, _) in pairs do
        let members = memberNames t
        Assert.True(members.Length > 0, $"{fsName t}: only {members.Length} public members found")

[<Fact>]
let ``every public F# function has a C# twin or a documented exclusion`` () =
    match csharpAssembly with
    | Error why -> Assert.Fail why
    | Ok assembly ->
        let missing =
            [ for (t, csName) in pairs do
                let twins =
                    match csharpType assembly csName with
                    | Some c -> memberNames c |> Set.ofList
                    | None -> Set.empty
                if (csharpType assembly csName).IsNone then
                    $"{csName} (the whole class)"
                for m in memberNames t do
                    let key = $"{fsName t}.{m}"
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
            let dot = key.LastIndexOf '.'
            let moduleName, name = key.Substring(0, dot), key.Substring(dot + 1)
            match pairs |> List.tryFind (fun (t, _) -> fsName t = moduleName) with
            | None -> $"{key}: the module is not mirrored"
            | Some (t, csName) ->
                let existsInFs = memberNames t |> List.contains name
                let hasTwin =
                    match csharpAssembly with
                    | Ok assembly ->
                        match csharpType assembly csName with
                        | Some c -> memberNames c |> List.contains (csharpName name)
                        | None -> false
                    | Error _ -> false
                if not existsInFs then $"{key}: no longer in the F# module"
                elif hasTwin then $"{key}: now has a C# twin" ]
    Assert.True(List.isEmpty stale, "Stale exclusions:\n  " + String.Join("\n  ", stale))
