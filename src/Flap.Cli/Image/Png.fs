namespace Flap.Cli.Image

open System
open System.Buffers.Binary
open System.IO
open System.IO.Compression

/// Reads PNG images: every colour type and bit depth, transparency (`tRNS`) and interlacing. Samples of 16 bits
/// keep their high byte. Colour profiles and gamma are ignored, checksums are not checked. Errors are a reason to
/// put after the file's name.
module Png =

    /// The most pixels `decode` takes: a small file can claim to be enormous.
    let maxPixels = 100_000_000L

    let private signature = [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy; 0x0Duy; 0x0Auy; 0x1Auy; 0x0Auy |]

    let private damaged = "the PNG is damaged or incomplete"

    /// The IHDR chunk.
    type private Header =
        { Width: int
          Height: int
          Depth: int
          ColourType: int
          Interlaced: bool }

    let private u32 (data: byte[]) (at: int) : uint32 = BinaryPrimitives.ReadUInt32BigEndian(ReadOnlySpan(data, at, 4))

    let private depthsOf (colourType: int) : int list =
        match colourType with
        | 0 -> [ 1; 2; 4; 8; 16 ]
        | 3 -> [ 1; 2; 4; 8 ]
        | 2
        | 4
        | 6 -> [ 8; 16 ]
        | _ -> []

    // The signature and IHDR, always the first chunk: 8 bytes, a length, a type and 13 bytes of data.
    let private header (data: byte[]) : Result<Header, string> =
        if data.Length < 8 || not (data.AsSpan(0, 8).SequenceEqual(ReadOnlySpan signature)) then
            Error "not a PNG image (no other format can be drawn)"
        elif data.Length < 29 || u32 data 8 <> 13u || u32 data 12 <> 0x49484452u then
            Error damaged
        else
            let width = u32 data 16
            let height = u32 data 20
            let depth = int data.[24]
            let colourType = int data.[25]

            if width = 0u
               || height = 0u
               || width > uint32 Int32.MaxValue
               || height > uint32 Int32.MaxValue
               || not (List.contains depth (depthsOf colourType))
               || data.[26] <> 0uy
               || data.[27] <> 0uy
               || data.[28] > 1uy then
                Error damaged
            else
                Ok
                    { Width = int width
                      Height = int height
                      Depth = depth
                      ColourType = colourType
                      Interlaced = data.[28] = 1uy }

    /// The width and height in pixels, from the header alone: the rest of the file is not looked at.
    let size (data: byte[]) : Result<int * int, string> =
        header data |> Result.map (fun h -> h.Width, h.Height)

    /// The chunks that matter: the palette, the transparency and the compressed pixels.
    type private Chunks =
        { Palette: byte[]
          Transparency: byte[]
          Pixels: byte[] }

    let private chunks (data: byte[]) : Result<Chunks, string> =
        let mutable palette = [||]
        let mutable transparency = [||]
        use pixels = new MemoryStream()
        let mutable at = 8
        let mutable ended = false
        let mutable broken = false

        while not ended && not broken do
            if at = data.Length then
                ended <- true // no IEND, but every chunk is whole
            elif data.Length - at < 12 || int64 (u32 data at) > int64 (data.Length - at - 12) then
                broken <- true
            else
                let length = int (u32 data at)
                let start = at + 8

                match u32 data (at + 4) with
                | 0x504C5445u -> palette <- Array.sub data start length // PLTE
                | 0x74524E53u -> transparency <- Array.sub data start length // tRNS
                | 0x49444154u -> pixels.Write(data, start, length) // IDAT
                | 0x49454E44u -> ended <- true // IEND
                | _ -> ()

                at <- start + length + 4

        if broken then
            Error damaged
        else
            Ok
                { Palette = palette
                  Transparency = transparency
                  Pixels = pixels.ToArray() }

    let private paeth (a: int) (b: int) (c: int) : int =
        let p = a + b - c
        let pa = abs (p - a)
        let pb = abs (p - b)
        let pc = abs (p - c)
        if pa <= pb && pa <= pc then a
        elif pb <= pc then b
        else c

    // Undoes a row's filter in place. `bpp` is the bytes in a whole pixel, at least 1.
    let private unfilter (filter: byte) (bpp: int) (row: byte[]) (above: byte[]) (length: int) : unit =
        for i in 0 .. length - 1 do
            let left = if i >= bpp then int row.[i - bpp] else 0
            let up = int above.[i]
            let upLeft = if i >= bpp then int above.[i - bpp] else 0

            let predicted =
                match filter with
                | 0uy -> 0
                | 1uy -> left
                | 2uy -> up
                | 3uy -> (left + up) / 2
                | 4uy -> paeth left up upLeft
                | _ -> raise (InvalidDataException())

            row.[i] <- byte ((int row.[i] + predicted) &&& 0xFF)

    // The passes of an interlaced image (Adam7) as `x, y, stepX, stepY`; one pass over everything otherwise.
    let private passes (interlaced: bool) : (int * int * int * int) list =
        if interlaced then
            [ 0, 0, 8, 8; 4, 0, 8, 8; 0, 4, 4, 8; 2, 0, 4, 4; 0, 2, 2, 4; 1, 0, 2, 2; 0, 1, 1, 2 ]
        else
            [ 0, 0, 1, 1 ]

    let private pixels (h: Header) (c: Chunks) : Bitmap =
        let samples =
            match h.ColourType with
            | 2 -> 3
            | 4 -> 2
            | 6 -> 4
            | _ -> 1

        let bitsPerPixel = samples * h.Depth
        let bpp = max 1 (bitsPerPixel / 8)
        let highest = (1 <<< h.Depth) - 1
        let out: byte[] = Array.zeroCreate (h.Width * h.Height * 4)

        // the one colour that tRNS makes transparent in a grey or RGB image, at the image's own depth
        let clear (i: int) =
            if c.Transparency.Length >= 2 * i + 2 then
                (int c.Transparency.[2 * i] <<< 8) ||| int c.Transparency.[2 * i + 1]
            else
                -1

        let clear0, clear1, clear2 = clear 0, clear 1, clear 2

        // sample `i` of a row, at the image's own depth
        let sample (row: byte[]) (i: int) : int =
            match h.Depth with
            | 8 -> int row.[i]
            | 16 -> (int row.[2 * i] <<< 8) ||| int row.[2 * i + 1]
            | d -> (int row.[i * d / 8] >>> (8 - d - i * d % 8)) &&& highest

        let to8 (v: int) : byte =
            match h.Depth with
            | 8 -> byte v
            | 16 -> byte (v >>> 8)
            | _ -> byte (v * 255 / highest)

        let put (row: byte[]) (i: int) (o: int) =
            let s k = sample row (i * samples + k)

            let set (r: byte) (g: byte) (b: byte) (a: byte) =
                out.[o] <- r
                out.[o + 1] <- g
                out.[o + 2] <- b
                out.[o + 3] <- a

            match h.ColourType with
            | 0 ->
                let v = s 0
                let g = to8 v
                set g g g (if v = clear0 then 0uy else 255uy)
            | 2 ->
                let r, g, b = s 0, s 1, s 2
                set (to8 r) (to8 g) (to8 b) (if r = clear0 && g = clear1 && b = clear2 then 0uy else 255uy)
            | 3 ->
                let v = s 0
                if 3 * v + 2 >= c.Palette.Length then raise (InvalidDataException())
                let a = if v < c.Transparency.Length then c.Transparency.[v] else 255uy
                set c.Palette.[3 * v] c.Palette.[3 * v + 1] c.Palette.[3 * v + 2] a
            | 4 ->
                let g = to8 (s 0)
                set g g g (to8 (s 1))
            | _ -> set (to8 (s 0)) (to8 (s 1)) (to8 (s 2)) (to8 (s 3))

        use source = new ZLibStream(new MemoryStream(c.Pixels), CompressionMode.Decompress)
        let filter: byte[] = Array.zeroCreate 1

        for x0, y0, stepX, stepY in passes h.Interlaced do
            let width = (h.Width - x0 + stepX - 1) / stepX
            let height = (h.Height - y0 + stepY - 1) / stepY

            // a small image has nothing in some passes, not even filter bytes
            if width > 0 && height > 0 then
                let length = int ((int64 width * int64 bitsPerPixel + 7L) / 8L)
                let mutable row: byte[] = Array.zeroCreate length
                let mutable above: byte[] = Array.zeroCreate length

                for y in 0 .. height - 1 do
                    source.ReadExactly(filter, 0, 1)
                    source.ReadExactly(row, 0, length)
                    unfilter filter.[0] bpp row above length

                    for x in 0 .. width - 1 do
                        put row x (((y0 + y * stepY) * h.Width + x0 + x * stepX) * 4)

                    let previous = above
                    above <- row
                    row <- previous

        { Bitmap.Width = h.Width
          Height = h.Height
          Rgba = out }

    /// The whole image. An image over `maxPixels` is refused before anything is unpacked.
    let decode (data: byte[]) : Result<Bitmap, string> =
        match header data with
        | Error e -> Error e
        | Ok h when int64 h.Width * int64 h.Height > maxPixels ->
            Error("the image is too large to draw (" + string h.Width + "x" + string h.Height + ")")
        | Ok h ->
            chunks data
            |> Result.bind (fun c ->
                try
                    Ok(pixels h c)
                with
                | :? InvalidDataException
                | :? EndOfStreamException -> Error damaged)
