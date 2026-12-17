#pragma warning disable CS8619

namespace Flap.CSharp;

/// <summary>C# twins of the F# <c>Context</c> module: the same functions, named in PascalCase, as extension methods where the F# function takes the context last.</summary>
public static class FlapContext
{
    /// <summary>C# twin of <c>Context.contains</c>.</summary>
    public static bool Contains(this global::Flap.Context ctx, string id) =>
        global::Flap.ContextModule.contains(id, ctx);

    /// <summary>
    /// Occurrences of a `Count` flag.
    /// </summary>
    public static int Count(this global::Flap.Context ctx, string id) =>
        global::Flap.ContextModule.count(id, ctx);

    /// <summary>
    /// Whether a flag is on, on the nearest command that has it.
    /// </summary>
    public static bool Flag(this global::Flap.Context ctx, string id) =>
        global::Flap.ContextModule.flag(id, ctx);

    /// <summary>
    /// Typed value of a required or defaulted arg. Throws `Failure` if it has no value or the key does not belong to
    /// the app&apos;s args, like `Matches.get`; use `tryGet` when it may be absent.
    /// </summary>
    public static T Get<T>(this global::Flap.Context ctx, global::Flap.ArgKey<T> k) =>
        global::Flap.ContextModule.get<T>(k, ctx);

    /// <summary>
    /// All typed values of an arg; empty if absent. Throws `Failure` only for a mistake in the app (see `Matches.tryGet`).
    /// </summary>
    public static global::System.Collections.Generic.IEnumerable<T> GetAll<T>(this global::Flap.Context ctx, global::Flap.ArgKey<T> k)
    {
        var result = global::Flap.ContextModule.getAll<T>(k, ctx);
        return result;
    }

    /// <summary>C# twin of <c>Context.getMany</c>.</summary>
    public static global::System.Collections.Generic.IEnumerable<string> GetMany(this global::Flap.Context ctx, string id)
    {
        var result = global::Flap.ContextModule.getMany(id, ctx);
        return result;
    }

    /// <summary>
    /// Value of a required or defaulted arg, by string id. Throws `Failure` if no command in the chain has a value, a
    /// mistake in the app like the one at `Matches.getString`; use `tryString` when it may be absent.
    /// </summary>
    public static string GetString(this global::Flap.Context ctx, string id) =>
        global::Flap.ContextModule.getString(id, ctx);

    /// <summary>
    /// The `Matches` of the deepest command, for anything not covered here.
    /// </summary>
    public static global::Flap.Matches Matches(this global::Flap.Context ctx) =>
        global::Flap.ContextModule.matches(ctx);

    /// <summary>
    /// The contract the host gave when it started this program as a plugin (`App.plugin`, `App.pluginAnyHost`): its
    /// name, the plugin name it resolved, its own path to call back and the contract version. `None` for a
    /// standalone program, and for a call that did not come through a run (`App.resolve`).
    /// </summary>
    public static global::Flap.PluginHost? PluginHost(this global::Flap.Context ctx)
    {
        var result = global::Flap.ContextModule.pluginHost(ctx);
        return global::Microsoft.FSharp.Core.OptionModule.ToObj(result);
    }

    /// <summary>
    /// Typed value of an arg (see `Arg.typed`), or `None` if absent. Throws `Failure` only for a mistake in the app
    /// (see `Matches.tryGet`).
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpOption<T> TryGet<T>(this global::Flap.Context ctx, global::Flap.ArgKey<T> k) =>
        global::Flap.ContextModule.tryGet<T>(k, ctx);

    /// <summary>C# twin of <c>Context.tryString</c>.</summary>
    public static string? TryString(this global::Flap.Context ctx, string id)
    {
        var result = global::Flap.ContextModule.tryString(id, ctx);
        return global::Microsoft.FSharp.Core.OptionModule.ToObj(result);
    }

}
