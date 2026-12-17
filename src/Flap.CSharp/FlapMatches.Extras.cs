using System;
using System.Diagnostics.CodeAnalysis;
using Microsoft.FSharp.Core;

namespace Flap.CSharp;

public static partial class FlapMatches
{
    /// <summary>
    /// The value of a typed arg, if it has one: <c>false</c> when the arg was not given and has no default.
    /// C# twin of <c>Matches.tryGet</c>, with an out parameter in place of an F# option.
    /// </summary>
    public static bool TryGet<T>(this Matches m, ArgKey<T> k, [MaybeNullWhen(false)] out T value)
    {
        var o = MatchesModule.tryGet(k, m);
        if (OptionModule.IsSome(o))
        {
            value = o.Value;
            return true;
        }
        value = default;
        return false;
    }

    /// <summary>
    /// Parse the value of arg <paramref name="id"/> with <paramref name="parse"/>. A failure is the error;
    /// otherwise <c>true</c> when the arg has a value (set in <paramref name="value"/>) and <c>false</c> when it has none.
    /// C# twin of <c>Matches.tryGetWith</c>.
    /// </summary>
    public static Result<bool, string> TryGetWith<T>(
        this Matches m, Func<string, Result<T, string>> parse, string id, [MaybeNullWhen(false)] out T value)
    {
        var fsParse = FuncConvert.FromFunc<string, FSharpResult<T, string>>(
            s => Fs.ResultFrom<T, string, T, string>(parse(s), x => x, x => x));
        var r = MatchesModule.tryGetWith(fsParse, id, m);
        value = default!;
        if (!r.IsOk)
        {
            return Result<bool, string>.Fail(r.ErrorValue);
        }
        if (OptionModule.IsSome(r.ResultValue))
        {
            value = r.ResultValue.Value!;
            return Result<bool, string>.Ok(true);
        }
        return Result<bool, string>.Ok(false);
    }
}
