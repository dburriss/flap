using System;

namespace Flap.CSharp;

public static partial class ConsoleAsk
{
    /// <summary>
    /// Use <paramref name="given"/> when it is there (the argument was given), otherwise ask. This is "pass
    /// <c>--name</c> or answer the prompt": <c>ConsoleAsk.IfMissing(m.GetString("name"), () => ConsoleAskText.Text(env, ...))</c>.
    /// For a value that is a class (a string, say); see <see cref="IfMissingStruct{T}"/> for a struct (an int, a bool).
    /// C# twin of <c>Ask.ifMissing</c>, with a nullable in place of an F# option.
    /// </summary>
    public static Result<T, global::Flap.Console.PromptError> IfMissing<T>(
        T? given, Func<Result<T, global::Flap.Console.PromptError>> ask)
        where T : class =>
        given is { } v ? Result<T, global::Flap.Console.PromptError>.Ok(v) : ask();

    /// <summary>
    /// Like <see cref="IfMissing{T}"/>, for a value that is a struct: <paramref name="given"/> is <c>null</c> when the
    /// argument was not given. C# twin of <c>Ask.ifMissing</c>.
    /// </summary>
    public static Result<T, global::Flap.Console.PromptError> IfMissingStruct<T>(
        T? given, Func<Result<T, global::Flap.Console.PromptError>> ask)
        where T : struct =>
        given is { } v ? Result<T, global::Flap.Console.PromptError>.Ok(v) : ask();
}
