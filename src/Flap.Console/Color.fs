namespace Flap.Console

/// A terminal colour: the 8 standard colours, their bright variants, a 256-colour palette index, or a 24-bit RGB value.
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
    /// An index into the xterm 256-colour palette: 0-15 are the standard and bright colours, 16-231 a
    /// 6x6x6 colour cube and 232-255 a grey ramp.
    | Ansi256 of byte

/// Parsing colours from text, and converting them to RGB. Pure.
module Color =

    // The xterm values of the 16 standard colours, in palette order (0-15).
    let private basic16 =
        [| (0uy, 0uy, 0uy)
           (205uy, 0uy, 0uy)
           (0uy, 205uy, 0uy)
           (205uy, 205uy, 0uy)
           (0uy, 0uy, 238uy)
           (205uy, 0uy, 205uy)
           (0uy, 205uy, 205uy)
           (229uy, 229uy, 229uy)
           (127uy, 127uy, 127uy)
           (255uy, 0uy, 0uy)
           (0uy, 255uy, 0uy)
           (255uy, 255uy, 0uy)
           (92uy, 92uy, 255uy)
           (255uy, 0uy, 255uy)
           (0uy, 255uy, 255uy)
           (255uy, 255uy, 255uy) |]

    let private cubeLevel (i: int) : byte = if i = 0 then 0uy else byte (55 + 40 * i)

    /// The RGB value of a palette index (0-255), using the xterm palette.
    let private paletteRgb (n: int) : byte * byte * byte =
        if n < 16 then
            basic16.[n]
        elif n < 232 then
            let i = n - 16
            cubeLevel (i / 36), cubeLevel ((i / 6) % 6), cubeLevel (i % 6)
        else
            let g = byte (8 + 10 * (n - 232))
            g, g, g

    /// The RGB value of a colour. The 16 standard colours use the xterm values; terminals themes may differ.
    let toRgb (c: Color) : byte * byte * byte =
        match c with
        | Black -> paletteRgb 0
        | Red -> paletteRgb 1
        | Green -> paletteRgb 2
        | Yellow -> paletteRgb 3
        | Blue -> paletteRgb 4
        | Magenta -> paletteRgb 5
        | Cyan -> paletteRgb 6
        | White -> paletteRgb 7
        | BrightBlack -> paletteRgb 8
        | BrightRed -> paletteRgb 9
        | BrightGreen -> paletteRgb 10
        | BrightYellow -> paletteRgb 11
        | BrightBlue -> paletteRgb 12
        | BrightMagenta -> paletteRgb 13
        | BrightCyan -> paletteRgb 14
        | BrightWhite -> paletteRgb 15
        | Ansi256 n -> paletteRgb (int n)
        | Rgb(r, g, b) -> r, g, b

    let private hexDigit (c: char) : int option =
        if c >= '0' && c <= '9' then Some(int c - int '0')
        elif c >= 'a' && c <= 'f' then Some(int c - int 'a' + 10)
        elif c >= 'A' && c <= 'F' then Some(int c - int 'A' + 10)
        else None

    /// Parse `#rrggbb`, `rrggbb`, `#rgb` or `rgb` (case-insensitive) into an `Rgb` colour.
    let tryHex (text: string) : Color option =
        let t = if text.StartsWith "#" then text.Substring 1 else text
        let digits = t |> Seq.map hexDigit |> Seq.toList

        if digits |> List.exists Option.isNone then
            None
        else
            match digits |> List.choose id with
            | [ r; g; b ] -> Some(Rgb(byte (r * 17), byte (g * 17), byte (b * 17)))
            | [ r1; r2; g1; g2; b1; b2 ] ->
                Some(Rgb(byte (r1 * 16 + r2), byte (g1 * 16 + g2), byte (b1 * 16 + b2)))
            | _ -> None

    /// Parse a colour name (case-insensitive): `black`, `red`, `green`, `yellow`, `blue`, `magenta`, `cyan`,
    /// `white`, their `bright` variants (`brightred`, `bright-red`, `bright red`) and `gray`/`grey` (bright black).
    let tryName (text: string) : Color option =
        let n = text.ToLowerInvariant().Replace("-", "").Replace("_", "").Replace(" ", "")

        match n with
        | "black" -> Some Black
        | "red" -> Some Red
        | "green" -> Some Green
        | "yellow" -> Some Yellow
        | "blue" -> Some Blue
        | "magenta" -> Some Magenta
        | "cyan" -> Some Cyan
        | "white" -> Some White
        | "gray"
        | "grey"
        | "brightblack" -> Some BrightBlack
        | "brightred" -> Some BrightRed
        | "brightgreen" -> Some BrightGreen
        | "brightyellow" -> Some BrightYellow
        | "brightblue" -> Some BrightBlue
        | "brightmagenta" -> Some BrightMagenta
        | "brightcyan" -> Some BrightCyan
        | "brightwhite" -> Some BrightWhite
        | _ -> None

    /// Parse a colour from a name (`tryName`), hex (`tryHex`) or `ansi256:N` with N from 0 to 255.
    let tryParse (text: string) : Color option =
        let t = text.Trim()

        if t.ToLowerInvariant().StartsWith "ansi256:" then
            let digits = t.Substring 8

            if digits <> "" && digits.Length <= 3 && digits |> Seq.forall (fun c -> c >= '0' && c <= '9') then
                let v = digits |> Seq.fold (fun acc c -> acc * 10 + (int c - int '0')) 0
                if v <= 255 then Some(Ansi256(byte v)) else None
            else
                None
        else
            match tryName t with
            | Some c -> Some c
            | None -> tryHex t
