using System;
using Microsoft.FSharp.Core;

namespace Flap.CSharp;

public static partial class ConsoleTerminal
{
    /// <summary>
    /// A subscription for a terminal that never reports a resize: the handler is never called, and the
    /// <see cref="Action"/> returned (which unsubscribes) does nothing. C# twin of <c>Terminal.noResize</c>.
    /// </summary>
    public static Action NoResize(Action<(int, int)> handler) => () => { };

    /// <summary>
    /// A terminal that writes through <paramref name="write"/> (text exactly as given, no newline added): to a
    /// <c>StringBuilder</c> in a test, or to a log. It does not read the console or the environment, so the same
    /// output comes out wherever it runs; <see cref="System"/> and <see cref="Stderr"/> give the real ones. Its size
    /// is fixed (see <c>WithSize</c>) and it never reports a resize. It has no colour, no links and Unicode glyphs
    /// unless said otherwise, and <paramref name="isTty"/> says whether spinners and bars animate (<c>true</c>) or
    /// print static lines (<c>false</c>). C# twin of building the <c>Terminal</c> record, whose fields are F# functions.
    /// </summary>
    public static global::Flap.Console.Terminal Create(
        Action<string> write,
        int width = 80,
        int height = 24,
        bool isTty = false,
        global::Flap.Console.ColourLevel? colourLevel = null,
        bool links = false,
        global::Flap.Console.GlyphSet? glyphs = null,
        global::Flap.Console.Theme? theme = null)
    {
        var level = colourLevel ?? global::Flap.Console.ColourLevel.NoColour;
        return new global::Flap.Console.Terminal(
            FuncConvert.FromAction(write),
            FuncConvert.FromFunc(() => width),
            FuncConvert.FromFunc(() => height),
            FuncConvert.FromFunc<FSharpFunc<Tuple<int, int>, Unit>, FSharpFunc<Unit, Unit>>(_ => FuncConvert.FromAction(() => { })),
            isTty,
            !level.Equals(global::Flap.Console.ColourLevel.NoColour),
            level,
            links,
            glyphs ?? global::Flap.Console.GlyphSet.Unicode,
            theme ?? global::Flap.Console.ThemeModule.defaultTheme);
    }
}
