/// No F# core types in the public API of `Flap.CSharp`: a C# caller never sees `FSharpResult`, `FSharpOption`,
/// `FSharpList`, `FSharpMap`, `FSharpFunc` or `Unit` in a parameter, a return type or a property.
///
/// This covers what `Flap.CSharp` declares. The F# model types it passes through (`Matches`, `Context`, ...)
/// have their own members, which are not checked here.
module Flap.CSharp.Tests.NoFSharpLeaks

open System
open System.Reflection
open Xunit

/// Deliberate leaks: `Type.Member` -> why. Keep it empty if you can.
let private allowed : Map<string, string> = Map.empty

let private csharp : Assembly = Assembly.Load(AssemblyName "Flap.CSharp")

/// The F# types a type mentions, looking through generics, arrays and by-ref.
let rec private fsharpTypes (t: Type) : string list =
    if t.IsByRef || t.IsArray || t.IsPointer then fsharpTypes (t.GetElementType())
    elif t.IsGenericParameter then []
    else
        let own = if not (isNull t.Namespace) && t.Namespace.StartsWith "Microsoft.FSharp" then [ t.Name.Split('`')[0] ] else []
        let inner = if t.IsGenericType then t.GetGenericArguments() |> Array.toList |> List.collect fsharpTypes else []
        own @ inner

let private report (owner: string) (used: string list) : string = owner + ": " + String.Join(", ", used)

let private leaksOf (t: Type) : string list =
    let flags = BindingFlags.Public ||| BindingFlags.Instance ||| BindingFlags.Static ||| BindingFlags.DeclaredOnly
    [ for m in t.GetMethods flags do
        // Property accessors are reported once, as the property.
        if not m.IsSpecialName then
            let used =
                (fsharpTypes m.ReturnType) @ (m.GetParameters() |> Array.toList |> List.collect (fun p -> fsharpTypes p.ParameterType))
                |> List.distinct
            if not used.IsEmpty then
                yield report (t.Name + "." + m.Name) used
      for p in t.GetProperties flags do
        let used = fsharpTypes p.PropertyType |> List.distinct
        if not used.IsEmpty then
            yield report (t.Name + "." + p.Name) used
      for c in t.GetConstructors flags do
        let used = c.GetParameters() |> Array.toList |> List.collect (fun p -> fsharpTypes p.ParameterType) |> List.distinct
        if not used.IsEmpty then
            yield report (t.Name + "..ctor") used ]

[<Fact>]
let ``the public API of Flap.CSharp has no F# core types`` () =
    let leaks =
        [ for t in csharp.GetExportedTypes() do
            for l in leaksOf t do
                let key = l.Substring(0, l.IndexOf ':')
                if not (allowed.ContainsKey key) then l ]
    Assert.True(
        List.isEmpty leaks,
        $"{leaks.Length} public members expose F# types (convert them, or add to `allowed` with a reason):\n  "
        + String.Join("\n  ", leaks))

[<Fact>]
let ``the scan sees what it should`` () =
    // Guards the scan itself: it must find the public classes, and it must flag an F# type when one is there.
    Assert.True(csharp.GetExportedTypes().Length > 0)
    Assert.NotEmpty(fsharpTypes typeof<Result<int, string>>)
    Assert.NotEmpty(fsharpTypes typeof<Func<string, Result<int, string>>>)
    Assert.Empty(fsharpTypes typeof<Func<string, int>>)
