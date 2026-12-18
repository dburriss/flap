using System.Collections.Generic;
using Microsoft.FSharp.Collections;

namespace Flap.CSharp;

public static partial class ConsoleBarChart
{
    /// <summary>
    /// Glyphs for a bar: a <paramref name="full"/> cell and the partial cells in order from the smallest, for example
    /// <c>CustomGlyphs("=", new[] { "-" })</c>. With no partials a bar is rounded to whole cells. Each glyph should be
    /// one column wide. C# twin of the <c>Custom</c> case of <c>ChartGlyphs</c>, which holds an F# list. Use
    /// <c>ChartGlyphs.Blocks</c> and <c>ChartGlyphs.Ascii</c> for the other two.
    /// </summary>
    public static global::Flap.Console.ChartGlyphs CustomGlyphs(string full, IEnumerable<string> partials) =>
        global::Flap.Console.ChartGlyphs.NewCustom(full, ListModule.OfSeq(partials));
}
