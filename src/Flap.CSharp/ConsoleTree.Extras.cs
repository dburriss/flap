using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.FSharp.Collections;
using Microsoft.FSharp.Core;

namespace Flap.CSharp;

public static partial class ConsoleTree
{
    /// <summary>
    /// Build a forest from a flat list and a parent function: items keep their order, and an item whose parent
    /// is <c>null</c>, or is not in the list, is a root. Items that form a cycle are shown once, starting at the
    /// first of them; an id used twice shows the first item only. A <c>null</c> key throws
    /// <see cref="System.ArgumentNullException"/>, as in F#. For a key that is a class (a string, say); see
    /// <see cref="OfFlatStruct{TA, TK}"/> for a key that is a struct (an int or a Guid). C# twin of <c>Tree.ofFlat</c>,
    /// with a nullable parent in place of an F# option.
    /// </summary>
    public static IReadOnlyList<global::Flap.Console.Tree> OfFlat<TA, TK>(
        Func<TA, TK> key, Func<TA, TK?> parent, Func<TA, string> label, IEnumerable<TA> items)
        where TK : class =>
        Build(key, a => parent(a) is { } p ? FSharpOption<TK>.Some(p) : FSharpOption<TK>.None, label, items);

    /// <summary>
    /// Like <see cref="OfFlat{TA, TK}"/>, for a key that is a struct: the parent is <c>null</c> for a root.
    /// C# twin of <c>Tree.ofFlat</c>.
    /// </summary>
    public static IReadOnlyList<global::Flap.Console.Tree> OfFlatStruct<TA, TK>(
        Func<TA, TK> key, Func<TA, TK?> parent, Func<TA, string> label, IEnumerable<TA> items)
        where TK : struct =>
        Build(key, a => parent(a) is { } p ? FSharpOption<TK>.Some(p) : FSharpOption<TK>.None, label, items);

    private static IReadOnlyList<global::Flap.Console.Tree> Build<TA, TK>(
        Func<TA, TK> key, Func<TA, FSharpOption<TK>> parent, Func<TA, string> label, IEnumerable<TA> items)
    {
        var forest = global::Flap.Console.TreeModule.ofFlat(
            FuncConvert.FromFunc(key),
            FuncConvert.FromFunc(parent),
            FuncConvert.FromFunc(label),
            ListModule.OfSeq(items));
        return forest.ToList();
    }
}
