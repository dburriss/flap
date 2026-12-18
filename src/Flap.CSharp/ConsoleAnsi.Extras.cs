using System.Collections.Generic;
using Microsoft.FSharp.Collections;

namespace Flap.CSharp;

public static partial class ConsoleAnsi
{
    /// <summary>
    /// A palette for HTML output: the default text and page background colours, and the 16 colours in palette order
    /// (black, red, green, yellow, blue, magenta, cyan, white, then the bright variants of the same). C# twin of building
    /// the <c>AnsiPalette</c> record, whose colours are an F# list.
    /// </summary>
    public static global::Flap.Console.AnsiPalette Palette(string foreground, string background, IEnumerable<string> colours) =>
        new(foreground, background, ListModule.OfSeq(colours));
}
