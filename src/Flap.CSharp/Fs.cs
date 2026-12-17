using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.FSharp.Collections;
using Microsoft.FSharp.Core;

namespace Flap.CSharp;

/// <summary>The conversions between F# values and the C# types of this package. Internal: callers never see F# types.</summary>
internal static class Fs
{
    public static Result<T, TError> ResultTo<TF, EF, T, TError>(FSharpResult<TF, EF> r, Func<TF, T> ok, Func<EF, TError> error) =>
        r.IsOk ? Result<T, TError>.Ok(ok(r.ResultValue)) : Result<T, TError>.Fail(error(r.ErrorValue));

    public static FSharpResult<TF, EF> ResultFrom<T, TError, TF, EF>(Result<T, TError> r, Func<T, TF> ok, Func<TError, EF> error) =>
        r.IsOk ? FSharpResult<TF, EF>.NewOk(ok(r.Value)) : FSharpResult<TF, EF>.NewError(error(r.Error));

    // A result with no value is, in C#, the error or null.
    public static TError? UnitResultTo<EF, TError>(FSharpResult<Unit, EF> r, Func<EF, TError> error) where TError : class =>
        r.IsOk ? null : error(r.ErrorValue);

    public static FSharpResult<Unit, EF> UnitResultFrom<TError, EF>(TError? e, Func<TError, EF> error) where TError : class =>
        e is null ? FSharpResult<Unit, EF>.NewOk(null!) : FSharpResult<Unit, EF>.NewError(error(e));

    public static T? OptionToRef<TF, T>(FSharpOption<TF> o, Func<TF, T> conv) where T : class =>
        OptionModule.IsNone(o) ? null : conv(o.Value);

    public static T? OptionToVal<TF, T>(FSharpOption<TF> o, Func<TF, T> conv) where T : struct =>
        OptionModule.IsNone(o) ? null : conv(o.Value);

    public static FSharpOption<TF> OptionFromRef<T, TF>(T? v, Func<T, TF> conv) where T : class =>
        v is null ? FSharpOption<TF>.None : FSharpOption<TF>.Some(conv(v));

    public static FSharpOption<TF> OptionFromVal<T, TF>(T? v, Func<T, TF> conv) where T : struct =>
        v.HasValue ? FSharpOption<TF>.Some(conv(v.Value)) : FSharpOption<TF>.None;

    public static async System.Threading.Tasks.Task<T> TaskMap<TF, T>(System.Threading.Tasks.Task<TF> task, Func<TF, T> conv) =>
        conv(await task.ConfigureAwait(false));

    public static IReadOnlyList<T> ListTo<TF, T>(FSharpList<TF> l, Func<TF, T> conv)
    {
        var items = new List<T>();
        foreach (var x in l)
        {
            items.Add(conv(x));
        }
        return items;
    }

    public static FSharpList<TF> ListFrom<T, TF>(IEnumerable<T> xs, Func<T, TF> conv) =>
        ListModule.OfSeq(xs.Select(conv));

    // An F# seq is an IEnumerable already: only its items are converted, lazily, as they are read.
    public static IEnumerable<T> SeqTo<TF, T>(IEnumerable<TF> xs, Func<TF, T> conv) => xs.Select(conv);

    public static IEnumerable<TF> SeqFrom<T, TF>(IEnumerable<T> xs, Func<T, TF> conv) => xs.Select(conv);
}
