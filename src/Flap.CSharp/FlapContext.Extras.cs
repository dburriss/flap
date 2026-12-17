using System.Diagnostics.CodeAnalysis;
using Microsoft.FSharp.Core;

namespace Flap.CSharp;

public static partial class FlapContext
{
    /// <summary>
    /// The value of a typed arg, if it has one: <c>false</c> when the arg was not given and has no default.
    /// C# twin of <c>Context.tryGet</c>, with an out parameter in place of an F# option.
    /// </summary>
    public static bool TryGet<T>(this Context ctx, ArgKey<T> k, [MaybeNullWhen(false)] out T value)
    {
        var o = ContextModule.tryGet(k, ctx);
        if (OptionModule.IsSome(o))
        {
            value = o.Value;
            return true;
        }
        value = default;
        return false;
    }

    /// <summary>Write to stdout (no newline is added). Same as <c>ctx.Out</c>, without the F# function type.</summary>
    public static void Write(this Context ctx, string text) => ctx.Out.Invoke(text);

    /// <summary>Write to stderr (no newline is added). Same as <c>ctx.Err</c>, without the F# function type.</summary>
    public static void WriteError(this Context ctx, string text) => ctx.Err.Invoke(text);
}
