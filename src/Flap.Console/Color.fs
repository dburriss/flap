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

/// How many colours a terminal can show. Ordered from none to most.
type ColourLevel =
    /// No colour at all (piped output, `NO_COLOR`, `TERM=dumb`).
    | NoColour
    /// The 16 standard and bright colours.
    | Colour16
    /// The 256-colour palette.
    | Colour256
    /// 24-bit colour.
    | TrueColour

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
        let t = if text.StartsWith("#", System.StringComparison.Ordinal) then text.Substring 1 else text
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

        if t.ToLowerInvariant().StartsWith("ansi256:", System.StringComparison.Ordinal) then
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

    let private ansi16 =
        [| Black
           Red
           Green
           Yellow
           Blue
           Magenta
           Cyan
           White
           BrightBlack
           BrightRed
           BrightGreen
           BrightYellow
           BrightBlue
           BrightMagenta
           BrightCyan
           BrightWhite |]

    let private distance (r1: byte, g1: byte, b1: byte) (r2: byte, g2: byte, b2: byte) : int =
        let d (a: byte) (b: byte) = int a - int b
        d r1 r2 * d r1 r2 + d g1 g2 * d g1 g2 + d b1 b2 * d b1 b2

    // The nearest of the 16 standard colours (ties go to the lower index).
    let private nearest16 (rgb: byte * byte * byte) : Color =
        let mutable best = 0
        let mutable bestD = System.Int32.MaxValue

        for i in 0..15 do
            let d = distance rgb basic16.[i]

            if d < bestD then
                best <- i
                bestD <- d

        ansi16.[best]

    // The index (0-5) of the cube level nearest to a channel value.
    let private cubeIndex (v: byte) : int =
        let mutable best = 0
        let mutable bestD = System.Int32.MaxValue

        for i in 0..5 do
            let d = abs (int v - int (cubeLevel i))

            if d < bestD then
                best <- i
                bestD <- d

        best

    // The nearest palette index in 16-255: the closest cube colour or grey-ramp entry, whichever is nearer.
    let private nearest256 (r: byte, g: byte, b: byte) : Color =
        let ri, gi, bi = cubeIndex r, cubeIndex g, cubeIndex b
        let cube = (cubeLevel ri, cubeLevel gi, cubeLevel bi)
        let avg = (int r + int g + int b) / 3
        let greyIdx = max 0 (min 23 ((avg - 8 + 5) / 10))
        let gv = byte (8 + 10 * greyIdx)
        let grey = (gv, gv, gv)

        if distance (r, g, b) grey < distance (r, g, b) cube then
            Ansi256(byte (232 + greyIdx))
        else
            Ansi256(byte (16 + 36 * ri + 6 * gi + bi))

    /// Convert a colour to what a terminal at `level` can show: `Rgb` goes to the nearest palette colour at
    /// `Colour256` or the nearest of the 16 at `Colour16`; palette indices 16-255 go to the nearest of the 16
    /// at `Colour16`; everything else is unchanged. `None` at `NoColour`.
    let downgrade (level: ColourLevel) (c: Color) : Color option =
        match level, c with
        | NoColour, _ -> None
        | TrueColour, _ -> Some c
        | Colour256, Rgb(r, g, b) -> Some(nearest256 (r, g, b))
        | Colour256, _ -> Some c
        | Colour16, Ansi256 n when n < 16uy -> Some ansi16.[int n]
        | Colour16, Ansi256 _
        | Colour16, Rgb _ -> Some(nearest16 (toRgb c))
        | Colour16, _ -> Some c

    // The linear-light value of an sRGB channel (WCAG 2.x).
    let private linear (v: byte) : float =
        let c = float v / 255.0
        if c <= 0.03928 then c / 12.92 else System.Math.Pow((c + 0.055) / 1.055, 2.4)

    /// The relative luminance of a colour, from 0.0 (black) to 1.0 (white), as WCAG defines it. The 16
    /// standard colours use the xterm values (see `toRgb`).
    let luminance (c: Color) : float =
        let r, g, b = toRgb c
        0.2126 * linear r + 0.7152 * linear g + 0.0722 * linear b

    /// The WCAG contrast ratio between two colours, from 1.0 (identical) to 21.0 (black on white). Body text
    /// should reach 4.5 (level AA). Symmetric.
    let contrastRatio (a: Color) (b: Color) : float =
        let la, lb = luminance a, luminance b
        (max la lb + 0.05) / (min la lb + 0.05)
