namespace Flap.Cli.Image

/// A decoded image: four bytes a pixel (red, green, blue, alpha; not premultiplied), row by row from the top.
type Bitmap =
    { Width: int
      Height: int
      Rgba: byte[] }

module Bitmap =

    /// The image at another size, each new pixel the average of the area it covers. Colours are weighted by their
    /// alpha, so the (often black) colour behind transparent pixels does not bleed into the edges.
    let resize (width: int) (height: int) (b: Bitmap) : Bitmap =
        let out: byte[] = Array.zeroCreate (width * height * 4)
        let stepX = float b.Width / float width
        let stepY = float b.Height / float height

        for y in 0 .. height - 1 do
            let y0 = float y * stepY
            let y1 = min (float b.Height) (y0 + stepY)
            let lastY = min (b.Height - 1) (int (ceil y1) - 1)

            for x in 0 .. width - 1 do
                let x0 = float x * stepX
                let x1 = min (float b.Width) (x0 + stepX)
                let lastX = min (b.Width - 1) (int (ceil x1) - 1)
                let mutable area = 0.0
                let mutable alpha = 0.0
                let mutable red = 0.0
                let mutable green = 0.0
                let mutable blue = 0.0

                for sy in int y0 .. lastY do
                    let coverY = min y1 (float (sy + 1)) - max y0 (float sy)

                    for sx in int x0 .. lastX do
                        let cover = coverY * (min x1 (float (sx + 1)) - max x0 (float sx))
                        let i = (sy * b.Width + sx) * 4
                        let a = cover * float b.Rgba.[i + 3]
                        area <- area + cover
                        alpha <- alpha + a
                        red <- red + a * float b.Rgba.[i]
                        green <- green + a * float b.Rgba.[i + 1]
                        blue <- blue + a * float b.Rgba.[i + 2]

                if alpha > 0.0 then
                    let o = (y * width + x) * 4
                    let toByte (v: float) = byte (max 0.0 (min 255.0 (v + 0.5)))
                    out.[o] <- toByte (red / alpha)
                    out.[o + 1] <- toByte (green / alpha)
                    out.[o + 2] <- toByte (blue / alpha)
                    out.[o + 3] <- toByte (alpha / area)

        { Width = width; Height = height; Rgba = out }
