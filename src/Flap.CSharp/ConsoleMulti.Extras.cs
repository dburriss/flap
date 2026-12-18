using System;
using System.Collections.Generic;
using Microsoft.FSharp.Collections;
using Microsoft.FSharp.Core;

namespace Flap.CSharp;

public static partial class ConsoleMulti
{
    /// <summary>
    /// One line of several drawn at once: the <paramref name="columns"/> to draw for the <paramref name="view"/> of a task.
    /// Once the task is finished, <paramref name="outcome"/> says whether it succeeded and its final message, and the
    /// line is then <c>✔ message</c> or <c>✘ message</c> instead of the columns. C# twin of building the
    /// <c>TaskLine</c> record, whose columns are an F# list and whose outcome is an F# option.
    /// </summary>
    public static global::Flap.Console.TaskLine TaskLine(
        IEnumerable<global::Flap.Console.LineColumn> columns,
        global::Flap.Console.TaskView view,
        (bool Succeeded, string Message)? outcome = null) =>
        new(
            ListModule.OfSeq(columns),
            view,
            outcome is { } o ? FSharpOption<Tuple<bool, string>>.Some(Tuple.Create(o.Succeeded, o.Message)) : FSharpOption<Tuple<bool, string>>.None);
}
