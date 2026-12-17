#pragma warning disable CS8619

namespace Flap.CSharp;

/// <summary>C# twins of the F# <c>Matches</c> module: the same functions, named in PascalCase, as extension methods where the F# function takes the matches last.</summary>
public static partial class FlapMatches
{
    /// <summary>
    /// True when the arg has a value / was supplied (including defaults).
    /// </summary>
    public static bool Contains(this global::Flap.Matches m, string id) =>
        global::Flap.MatchesModule.contains(id, m);

    /// <summary>
    /// Occurrences of a `Count` flag.
    /// </summary>
    public static int Count(this global::Flap.Matches m, string id) =>
        global::Flap.MatchesModule.count(id, m);

    /// <summary>C# twin of <c>Matches.empty</c>.</summary>
    public static global::Flap.Matches Empty(string name) =>
        global::Flap.MatchesModule.empty(name);

    /// <summary>
    /// Raw words passed to an external subcommand or a passthrough (`Matches.External`); empty for any other command.
    /// </summary>
    public static global::System.Collections.Generic.IReadOnlyList<string> ExternalArgs(this global::Flap.Matches m)
    {
        var result = global::Flap.MatchesModule.externalArgs(m);
        return global::Flap.CSharp.Fs.ListTo<string, string>(result, v1 => v1);
    }

    /// <summary>
    /// Whether a flag (`SetTrue`/`SetFalse`) is on.
    /// </summary>
    public static bool Flag(this global::Flap.Matches m, string id) =>
        global::Flap.MatchesModule.flag(id, m);

    /// <summary>
    /// Typed value of a required/defaulted arg. Throws `Failure` if it has no value (an optional arg without a default:
    /// use `tryGet`) or, as for `tryGet`, when the key does not belong to these matches.
    /// </summary>
    public static T Get<T>(this global::Flap.Matches m, global::Flap.ArgKey<T> k) =>
        global::Flap.MatchesModule.get<T>(k, m);

    /// <summary>
    /// All typed values of an arg (`append`, `manyValues`, `numArgs`); empty if absent. Throws `Failure` only for the
    /// mistake in the app described at `tryGet`.
    /// </summary>
    public static global::System.Collections.Generic.IReadOnlyList<T> GetAll<T>(this global::Flap.Matches m, global::Flap.ArgKey<T> k)
    {
        var result = global::Flap.MatchesModule.getAll<T>(k, m);
        return global::Flap.CSharp.Fs.ListTo<T, T>(result, v1 => v1);
    }

    /// <summary>C# twin of <c>Matches.getBool</c>.</summary>
    public static global::Flap.CSharp.Result<bool, string> GetBool(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.getBool(id, m);
        return global::Flap.CSharp.Fs.ResultTo<bool, string, bool, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>C# twin of <c>Matches.getFloat</c>.</summary>
    public static global::Flap.CSharp.Result<global::System.Double, string> GetFloat(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.getFloat(id, m);
        return global::Flap.CSharp.Fs.ResultTo<global::System.Double, string, global::System.Double, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>C# twin of <c>Matches.getInt</c>.</summary>
    public static global::Flap.CSharp.Result<int, string> GetInt(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.getInt(id, m);
        return global::Flap.CSharp.Fs.ResultTo<int, string, int, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>C# twin of <c>Matches.getMany</c>.</summary>
    public static global::System.Collections.Generic.IReadOnlyList<string> GetMany(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.getMany(id, m);
        return global::Flap.CSharp.Fs.ListTo<string, string>(result, v1 => v1);
    }

    /// <summary>C# twin of <c>Matches.getManyWith</c>.</summary>
    public static global::Flap.CSharp.Result<global::System.Collections.Generic.IReadOnlyList<T>, string> GetManyWith<T>(this global::Flap.Matches m, global::System.Func<string, global::Flap.CSharp.Result<T, string>> parse, string id)
    {
        var result = global::Flap.MatchesModule.getManyWith<T>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => global::Flap.CSharp.Fs.ResultFrom<T, string, T, string>(parse(v1), v2 => v2, v3 => v3)), id, m);
        return global::Flap.CSharp.Fs.ResultTo<global::Microsoft.FSharp.Collections.FSharpList<T>, string, global::System.Collections.Generic.IReadOnlyList<T>, string>(result, v4 => global::Flap.CSharp.Fs.ListTo<T, T>(v4, v5 => v5), v6 => v6);
    }

    /// <summary>
    /// Value of a required/defaulted arg, by string id. Throws `Failure` if the arg has no value, which is a mistake in
    /// the app (the id is not one it defined, or the arg is optional and has no default): use `tryString` when the
    /// value may be absent. (Like clap&apos;s `get_one().unwrap()`.)
    /// </summary>
    public static string GetString(this global::Flap.Matches m, string id) =>
        global::Flap.MatchesModule.getString(id, m);

    /// <summary>
    /// Required typed access using an explicit parser. Error if absent or if the value does not parse.
    /// </summary>
    public static global::Flap.CSharp.Result<T, string> GetWith<T>(this global::Flap.Matches m, global::System.Func<string, global::Flap.CSharp.Result<T, string>> parse, string id)
    {
        var result = global::Flap.MatchesModule.getWith<T>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => global::Flap.CSharp.Fs.ResultFrom<T, string, T, string>(parse(v1), v2 => v2, v3 => v3)), id, m);
        return global::Flap.CSharp.Fs.ResultTo<T, string, T, string>(result, v4 => v4, v5 => v5);
    }

    /// <summary>
    /// The index in the argument list (after `@file` expansion; a subcommand&apos;s words count from the start of the
    /// whole list) of the word each typed value came from, in command line order. For `-x a b -x c` that is
    /// `[1; 2; 4]`; for an attached value (`-xa`, `--x=a`) the index of that word. Empty when not typed.
    /// </summary>
    public static global::System.Collections.Generic.IReadOnlyList<int> IndicesOf(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.indicesOf(id, m);
        return global::Flap.CSharp.Fs.ListTo<int, int>(result, v1 => v1);
    }

    /// <summary>
    /// Each appearance of the arg on the command line, in order, with where it was (`Occurrence`). Empty when the
    /// arg was not typed: values from the environment, config or defaults are not occurrences.
    /// </summary>
    public static global::System.Collections.Generic.IReadOnlyList<global::Flap.Occurrence> OccurrenceList(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.occurrenceList(id, m);
        return global::Flap.CSharp.Fs.ListTo<global::Flap.Occurrence, global::Flap.Occurrence>(result, v1 => v1);
    }

    /// <summary>
    /// The values of each appearance of the arg, grouped: `-x a b -x c` gives `[ [&quot;a&quot;; &quot;b&quot;]; [&quot;c&quot;] ]`
    /// for `x` (with `Arg.append` and `Arg.numArgs 1 2`). `getMany` is still the flat list. Unlike `getMany`
    /// it shows what was typed, so with `ArgAction.Set` it keeps the values that a later appearance replaced.
    /// </summary>
    public static global::System.Collections.Generic.IReadOnlyList<global::System.Collections.Generic.IReadOnlyList<string>> Occurrences(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.occurrences(id, m);
        return global::Flap.CSharp.Fs.ListTo<global::Microsoft.FSharp.Collections.FSharpList<string>, global::System.Collections.Generic.IReadOnlyList<string>>(result, v1 => global::Flap.CSharp.Fs.ListTo<string, string>(v1, v2 => v2));
    }

    /// <summary>C# twin of <c>Matches.subcommand</c>.</summary>
    public static (string, global::Flap.Matches)? Subcommand(this global::Flap.Matches m)
    {
        var result = global::Flap.MatchesModule.subcommand(m);
        return global::Flap.CSharp.Fs.OptionToVal<global::System.Tuple<string, global::Flap.Matches>, (string, global::Flap.Matches)>(result, v1 => (v1.Item1, v1.Item2));
    }

    /// <summary>C# twin of <c>Matches.tryBool</c>.</summary>
    public static global::Flap.CSharp.Result<bool?, string> TryBool(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.tryBool(id, m);
        return global::Flap.CSharp.Fs.ResultTo<global::Microsoft.FSharp.Core.FSharpOption<bool>, string, bool?, string>(result, v1 => global::Flap.CSharp.Fs.OptionToVal<bool, bool>(v1, v2 => v2), v3 => v3);
    }

    /// <summary>C# twin of <c>Matches.tryFloat</c>.</summary>
    public static global::Flap.CSharp.Result<global::System.Double?, string> TryFloat(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.tryFloat(id, m);
        return global::Flap.CSharp.Fs.ResultTo<global::Microsoft.FSharp.Core.FSharpOption<global::System.Double>, string, global::System.Double?, string>(result, v1 => global::Flap.CSharp.Fs.OptionToVal<global::System.Double, global::System.Double>(v1, v2 => v2), v3 => v3);
    }

    /// <summary>
    /// Optional typed access: Ok None if absent, Error if present but not parseable.
    /// </summary>
    public static global::Flap.CSharp.Result<int?, string> TryInt(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.tryInt(id, m);
        return global::Flap.CSharp.Fs.ResultTo<global::Microsoft.FSharp.Core.FSharpOption<int>, string, int?, string>(result, v1 => global::Flap.CSharp.Fs.OptionToVal<int, int>(v1, v2 => v2), v3 => v3);
    }

    /// <summary>C# twin of <c>Matches.tryString</c>.</summary>
    public static string? TryString(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.tryString(id, m);
        return global::Flap.CSharp.Fs.OptionToRef<string, string>(result, v1 => v1);
    }

    /// <summary>
    /// Matches of a specific subcommand, if it was used.
    /// </summary>
    public static global::Flap.Matches? TrySubcommand(this global::Flap.Matches m, string name)
    {
        var result = global::Flap.MatchesModule.trySubcommand(name, m);
        return global::Flap.CSharp.Fs.OptionToRef<global::Flap.Matches, global::Flap.Matches>(result, v1 => v1);
    }

    /// <summary>C# twin of <c>Matches.valueSource</c>.</summary>
    public static global::Flap.ValueSource? ValueSource(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.valueSource(id, m);
        return global::Flap.CSharp.Fs.OptionToRef<global::Flap.ValueSource, global::Flap.ValueSource>(result, v1 => v1);
    }

    /// <summary>
    /// Deprecated args, aliases, values and subcommands the command line used (see `Arg.deprecated`), in order, for
    /// this command and the subcommands below it; read it on the root `Matches`. `Command.parse` and `run` print them.
    /// </summary>
    public static global::System.Collections.Generic.IReadOnlyList<global::Flap.Warning> Warnings(this global::Flap.Matches m)
    {
        var result = global::Flap.MatchesModule.warnings(m);
        return global::Flap.CSharp.Fs.ListTo<global::Flap.Warning, global::Flap.Warning>(result, v1 => v1);
    }

}
