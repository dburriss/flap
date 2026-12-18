using System.Collections.Generic;
using Microsoft.FSharp.Collections;

namespace Flap.CSharp;

public static partial class ConsoleTable
{
    /// <summary>
    /// A rule after each listed body row (0-based; the last row never gets one), for <c>Separators</c>.
    /// C# twin of the <c>AfterRows</c> case of <c>Separators</c>, which holds an F# list.
    /// </summary>
    public static global::Flap.Console.Separators AfterRows(IEnumerable<int> rows) =>
        global::Flap.Console.Separators.NewAfterRows(ListModule.OfSeq(rows));
}
