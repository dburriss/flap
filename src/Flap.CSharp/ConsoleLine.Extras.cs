using System;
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

    /// <summary>
    /// A snapshot of one task, everything a line needs (time is passed in as <paramref name="elapsedMs"/>, so
    /// rendering is pure). <paramref name="length"/> is the total, <c>null</c> for an open-ended task. C# twin of
    /// building the <c>TaskView</c> record, whose total is an F# option.
    /// </summary>
    public static global::Flap.Console.TaskView TaskView(
        string message, long pos, long? length, global::Flap.Console.ProgressUnit unit, long elapsedMs, bool finished, int tick) =>
        new(message, pos, length is { } l ? FSharpOption<long>.Some(l) : FSharpOption<long>.None, unit, elapsedMs, finished, tick);
}
