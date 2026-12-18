using Microsoft.FSharp.Core;

namespace Flap.CSharp;

public static partial class ConsoleLine
{
    /// <summary>
    /// A bar column. With no <paramref name="width"/> it takes whatever space is left. C# twin of the <c>Bar</c>
    /// case of <c>LineColumn</c>, which holds an F# option.
    /// </summary>
    public static global::Flap.Console.LineColumn Bar(global::Flap.Console.BarStyle style, int? width = null) =>
        global::Flap.Console.LineColumn.NewBar(style, width is { } w ? FSharpOption<int>.Some(w) : FSharpOption<int>.None);
}
