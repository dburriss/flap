namespace Flap.CSharp;

public static partial class ConsoleColour
{
    /// <summary>A 24-bit colour. C# twin of the <c>Rgb</c> case of <c>Color</c>.</summary>
    public static global::Flap.Console.Color Rgb(byte red, byte green, byte blue) =>
        global::Flap.Console.Color.NewRgb(red, green, blue);

    /// <summary>A colour of the 256-colour palette. C# twin of the <c>Ansi256</c> case of <c>Color</c>.</summary>
    public static global::Flap.Console.Color Ansi256(byte index) =>
        global::Flap.Console.Color.NewAnsi256(index);
}
