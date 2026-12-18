/// How the generator maps F# shapes that no mirrored module uses yet (so the generated files do not cover them):
/// `seq`, generic constraints, `unit -> unit` arguments and clashing names.
module Flap.CSharp.Tests.GeneratorMappingTests

open System
open Xunit
open Flap.CSharp.Gen

/// `conv` names its lambdas from a counter shared with `files ()`: generate first, so a test running beside the
/// drift test cannot change the generated names.
let private conv inb (t: Type) e =
    Generator.files () |> ignore
    Generator.conv inb t e

let private enumerable (e: string) = $"global::System.Collections.Generic.IEnumerable<{e}>"

[<Fact>]
let ``a seq is an IEnumerable both ways, passed through when its items need no conversion`` () =
    Assert.Equal(enumerable "int", Generator.pubD true typeof<seq<int>>)
    Assert.Equal(enumerable "int", Generator.pubD false typeof<seq<int>>)
    Assert.False(Generator.needsConv typeof<seq<string>>)
    Assert.Equal("xs", conv true typeof<seq<string>> "xs")
    Assert.Equal("xs", conv false typeof<seq<string>> "xs")

[<Fact>]
let ``a seq of items that need conversion converts them lazily`` () =
    Assert.Equal(enumerable "global::System.Collections.Generic.IReadOnlyList<int>", Generator.pubD false typeof<seq<int list>>)
    Assert.Equal(enumerable (enumerable "int"), Generator.pubD true typeof<seq<int list>>)
    Assert.True(Generator.needsConv typeof<seq<int option>>)
    Assert.StartsWith("global::Flap.CSharp.Fs.SeqTo<", conv false typeof<seq<int list>> "xs")
    Assert.StartsWith("global::Flap.CSharp.Fs.SeqFrom<", conv true typeof<seq<int list>> "xs")

[<Fact>]
let ``a list is still an IEnumerable in and an IReadOnlyList out`` () =
    Assert.Equal(enumerable "int", Generator.pubD true typeof<int list>)
    Assert.Equal("global::System.Collections.Generic.IReadOnlyList<int>", Generator.pubD false typeof<int list>)

[<Fact>]
let ``a unit -> unit argument becomes an F# function from an Action`` () =
    Assert.Equal("global::System.Action", Generator.pubD true typeof<unit -> unit>)
    Assert.StartsWith("global::Microsoft.FSharp.Core.FuncConvert.FromAction(() => f())", conv true typeof<unit -> unit> "f")

type private Constrained =
    static member Ref<'a when 'a: not struct and 'a: (new: unit -> 'a)>(x: 'a) = x
    static member Val<'a when 'a: struct>(x: 'a) = x
    static member Typed<'a when 'a :> IComparable>(x: 'a) = x
    static member Eq<'a when 'a: equality>(x: 'a) = x

let private whereOf name =
    Generator.whereClauses (typeof<Constrained>.GetMethod(name, Reflection.BindingFlags.Static ||| Reflection.BindingFlags.Public ||| Reflection.BindingFlags.NonPublic))

[<Fact>]
let ``IL constraints become C# where clauses, and F# equality needs none`` () =
    Assert.Equal(" where TA : class, new()", whereOf "Ref")
    Assert.Equal(" where TA : struct", whereOf "Val")
    Assert.Equal(" where TA : global::System.IComparable", whereOf "Typed")
    Assert.Equal("", whereOf "Eq")

[<Fact>]
let ``members that would share a C# name are reported, as is one named like its class`` () =
    Assert.Empty(Generator.clashes "ConsoleTree" [ "Leaf", "Tree.leaf"; "Node", "Tree.node" ])
    let found = Generator.clashes "ConsoleTree" [ "Leaf", "Tree.leaf"; "Leaf", "Tree.Leaf"; "ConsoleTree", "Tree.consoleTree" ]
    Assert.Equal(2, found.Length)
    Assert.Contains("Tree.leaf and Tree.Leaf", found[0])
    Assert.Contains("name of its class", found[1])

[<Fact>]
let ``a unit argument among others is not a parameter of the public delegate`` () =
    // `unit -> int -> unit`: the C# delegate is `Action<int>`, so only the int is passed on, and the F# function
    // is handed the unit it expects when it is called the other way.
    Assert.Equal("global::System.Action<int>", Generator.pubD true typeof<unit -> int -> unit>)
    let into = conv true typeof<unit -> int -> unit> "f"
    Assert.Matches(@"FromAction<global::Microsoft\.FSharp\.Core\.Unit, int>\(\(v\d+, v\d+\) => f\(v\d+\)\)", into)
    let out = conv false typeof<unit -> int -> unit> "g"
    Assert.Matches(@"\(\(v\d+\) => g\.Invoke\(null!\)\.Invoke\(v\d+\)\)", out)
