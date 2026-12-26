namespace Flap.Cli.Image

open Flap.Console

/// Images as text: each cell is two pixels, one above the other, drawn as `▀` in the colour of the upper one on
/// a background of the lower one.
module Blocks =

    /// The image over `cols` by `rows` cells, as lines, in the colours `level` has. A pixel that is more
    /// transparent than not is left out, so the terminal's background shows.
    let draw (level: ColourLevel) (cols: int) (rows: int) (image: Bitmap) : string list =
        let small = Bitmap.resize cols (rows * 2) image

        let colourAt (x: int) (y: int) : Color option =
            let i = (y * cols + x) * 4

            if small.Rgba.[i + 3] < 128uy then
                None
            else
                Color.downgrade level (Rgb(small.Rgba.[i], small.Rgba.[i + 1], small.Rgba.[i + 2]))

        let render (count: int) (upper: Color option, lower: Color option) : string =
            let text (glyph: string) = String.replicate count glyph

            match upper, lower with
            | None, None -> text " "
            | Some c, None -> Style.renderAt level (Style.empty |> Style.fg c) (text "▀")
            | None, Some c -> Style.renderAt level (Style.empty |> Style.fg c) (text "▄")
            | Some u, Some l -> Style.renderAt level (Style.empty |> Style.fg u |> Style.bg l) (text "▀")

        [ for row in 0 .. rows - 1 do
              let sb = System.Text.StringBuilder()
              let mutable run = 1
              let mutable current = colourAt 0 (2 * row), colourAt 0 (2 * row + 1)

              // neighbours that look the same share their escape sequences
              for x in 1 .. cols - 1 do
                  let next = colourAt x (2 * row), colourAt x (2 * row + 1)

                  if next = current then
                      run <- run + 1
                  else
                      sb.Append(render run current) |> ignore
                      current <- next
                      run <- 1

              sb.Append(render run current).ToString() ]
