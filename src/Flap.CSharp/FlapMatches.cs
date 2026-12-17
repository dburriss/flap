#pragma warning disable CS8619

namespace Flap.CSharp;

/// <summary>C# twins of the F# <c>Matches</c> module: the same functions, named in PascalCase, as extension methods where the F# function takes the matches last.</summary>
public static class FlapMatches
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
    public static global::System.Collections.Generic.IEnumerable<string> ExternalArgs(this global::Flap.Matches m)
    {
        var result = global::Flap.MatchesModule.externalArgs(m);
        return result;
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
    public static global::System.Collections.Generic.IEnumerable<T> GetAll<T>(this global::Flap.Matches m, global::Flap.ArgKey<T> k)
    {
        var result = global::Flap.MatchesModule.getAll<T>(k, m);
        return result;
    }

    /// <summary>C# twin of <c>Matches.getBool</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<bool, string> GetBool(this global::Flap.Matches m, string id) =>
        global::Flap.MatchesModule.getBool(id, m);

    /// <summary>C# twin of <c>Matches.getFloat</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.Double, string> GetFloat(this global::Flap.Matches m, string id) =>
        global::Flap.MatchesModule.getFloat(id, m);

    /// <summary>C# twin of <c>Matches.getInt</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<int, string> GetInt(this global::Flap.Matches m, string id) =>
        global::Flap.MatchesModule.getInt(id, m);

    /// <summary>C# twin of <c>Matches.getMany</c>.</summary>
    public static global::System.Collections.Generic.IEnumerable<string> GetMany(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.getMany(id, m);
        return result;
    }

    /// <summary>C# twin of <c>Matches.getManyWith</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::Microsoft.FSharp.Collections.FSharpList<T>, string> GetManyWith<T>(this global::Flap.Matches m, global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>> parse, string id) =>
        global::Flap.MatchesModule.getManyWith<T>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => parse(v1)), id, m);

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
    public static global::Microsoft.FSharp.Core.FSharpResult<T, string> GetWith<T>(this global::Flap.Matches m, global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>> parse, string id) =>
        global::Flap.MatchesModule.getWith<T>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => parse(v1)), id, m);

    /// <summary>
    /// The index in the argument list (after `@file` expansion; a subcommand&apos;s words count from the start of the
    /// whole list) of the word each typed value came from, in command line order. For `-x a b -x c` that is
    /// `[1; 2; 4]`; for an attached value (`-xa`, `--x=a`) the index of that word. Empty when not typed.
    /// </summary>
    public static global::System.Collections.Generic.IEnumerable<int> IndicesOf(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.indicesOf(id, m);
        return result;
    }

    /// <summary>
    /// Each appearance of the arg on the command line, in order, with where it was (`Occurrence`). Empty when the
    /// arg was not typed: values from the environment, config or defaults are not occurrences.
    /// </summary>
    public static global::System.Collections.Generic.IEnumerable<global::Flap.Occurrence> OccurrenceList(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.occurrenceList(id, m);
        return result;
    }

    /// <summary>
    /// The values of each appearance of the arg, grouped: `-x a b -x c` gives `[ [&quot;a&quot;; &quot;b&quot;]; [&quot;c&quot;] ]`
    /// for `x` (with `Arg.append` and `Arg.numArgs 1 2`). `getMany` is still the flat list. Unlike `getMany`
    /// it shows what was typed, so with `ArgAction.Set` it keeps the values that a later appearance replaced.
    /// </summary>
    public static global::System.Collections.Generic.IEnumerable<global::System.Collections.Generic.IEnumerable<string>> Occurrences(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.occurrences(id, m);
        return result;
    }

    /// <summary>C# twin of <c>Matches.subcommand</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpOption<global::System.Tuple<string, global::Flap.Matches>> Subcommand(this global::Flap.Matches m) =>
        global::Flap.MatchesModule.subcommand(m);

    /// <summary>C# twin of <c>Matches.tryBool</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::Microsoft.FSharp.Core.FSharpOption<bool>, string> TryBool(this global::Flap.Matches m, string id) =>
        global::Flap.MatchesModule.tryBool(id, m);

    /// <summary>C# twin of <c>Matches.tryFloat</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::Microsoft.FSharp.Core.FSharpOption<global::System.Double>, string> TryFloat(this global::Flap.Matches m, string id) =>
        global::Flap.MatchesModule.tryFloat(id, m);

    /// <summary>
    /// Typed value of an arg, or `None` if absent. Its value was checked during parsing, so this throws `Failure` only
    /// for a mistake in the app: the arg was not added with `Command.argKey`, or `k` reads another command&apos;s matches.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpOption<T> TryGet<T>(this global::Flap.Matches m, global::Flap.ArgKey<T> k) =>
        global::Flap.MatchesModule.tryGet<T>(k, m);

    /// <summary>
    /// Typed access using an explicit parser (see `Value`). Error if the value does not parse.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::Microsoft.FSharp.Core.FSharpOption<T>, string> TryGetWith<T>(this global::Flap.Matches m, global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>> parse, string id) =>
        global::Flap.MatchesModule.tryGetWith<T>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => parse(v1)), id, m);

    /// <summary>
    /// Optional typed access: Ok None if absent, Error if present but not parseable.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::Microsoft.FSharp.Core.FSharpOption<int>, string> TryInt(this global::Flap.Matches m, string id) =>
        global::Flap.MatchesModule.tryInt(id, m);

    /// <summary>C# twin of <c>Matches.tryString</c>.</summary>
    public static string? TryString(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.tryString(id, m);
        return global::Microsoft.FSharp.Core.OptionModule.ToObj(result);
    }

    /// <summary>
    /// Matches of a specific subcommand, if it was used.
    /// </summary>
    public static global::Flap.Matches? TrySubcommand(this global::Flap.Matches m, string name)
    {
        var result = global::Flap.MatchesModule.trySubcommand(name, m);
        return global::Microsoft.FSharp.Core.OptionModule.ToObj(result);
    }

    /// <summary>C# twin of <c>Matches.valueSource</c>.</summary>
    public static global::Flap.ValueSource? ValueSource(this global::Flap.Matches m, string id)
    {
        var result = global::Flap.MatchesModule.valueSource(id, m);
        return global::Microsoft.FSharp.Core.OptionModule.ToObj(result);
    }

    /// <summary>
    /// Deprecated args, aliases, values and subcommands the command line used (see `Arg.deprecated`), in order, for
    /// this command and the subcommands below it; read it on the root `Matches`. `Command.parse` and `run` print them.
    /// </summary>
    public static global::System.Collections.Generic.IEnumerable<global::Flap.Warning> Warnings(this global::Flap.Matches m)
    {
        var result = global::Flap.MatchesModule.warnings(m);
        return result;
    }

}
