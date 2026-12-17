#pragma warning disable CS8619

namespace Flap.CSharp;

/// <summary>C# twins of the F# <c>HandlerError</c> module: the same functions, named in PascalCase, as extension methods where the F# function takes the handlererror last.</summary>
public static partial class FlapHandlerError
{
    /// <summary>
    /// An error with a message and exit code 1.
    /// </summary>
    public static global::Flap.HandlerError Fail(string message) =>
        global::Flap.HandlerErrorModule.fail(message);

    /// <summary>
    /// Exit with this code instead of 1.
    /// </summary>
    public static global::Flap.HandlerError WithCode(this global::Flap.HandlerError e, int code) =>
        global::Flap.HandlerErrorModule.withCode(code, e);

    /// <summary>
    /// Add a `tip:` line.
    /// </summary>
    public static global::Flap.HandlerError WithTip(this global::Flap.HandlerError e, string tip) =>
        global::Flap.HandlerErrorModule.withTip(tip, e);

}
