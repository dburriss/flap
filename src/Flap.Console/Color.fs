namespace Flap.Console

/// A terminal colour: the 8 standard colours, their bright variants, or a 24-bit RGB value.
type Color =
    | Black
    | Red
    | Green
    | Yellow
    | Blue
    | Magenta
    | Cyan
    | White
    | BrightBlack
    | BrightRed
    | BrightGreen
    | BrightYellow
    | BrightBlue
    | BrightMagenta
    | BrightCyan
    | BrightWhite
    | Rgb of byte * byte * byte
