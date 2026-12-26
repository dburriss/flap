namespace Flap.Cli.Image

open System

/// The Kitty graphics protocol (https://sw.kovidgoyal.net/kitty/graphics-protocol/).
module Kitty =

    /// The most base64 characters the protocol allows in one escape sequence.
    let private chunkSize = 4096

    /// The escape sequences that draw a PNG over `cols` by `rows` cells from the cursor, which stays where it is
    /// (`C=1`). The PNG is sent whole, in the sequence itself (`t=d`), so it also works over ssh. The terminal is
    /// told to say nothing back (`q=2`): an answer would be typed at the shell's prompt.
    let draw (cols: int) (rows: int) (png: byte[]) : string =
        let data = Convert.ToBase64String png
        let sb = Text.StringBuilder(data.Length + data.Length / 200 + 64)
        let mutable at = 0

        while at < data.Length do
            let length = min chunkSize (data.Length - at)

            // only the first sequence says what to do; the others carry on from it
            sb.Append("\u001b_G").Append(if at = 0 then "a=T,f=100,t=d,C=1,c=" + string cols + ",r=" + string rows + "," else "")
              .Append("q=2,m=").Append(if at + length < data.Length then "1" else "0").Append(';')
              .Append(data, at, length).Append("\u001b\\")
            |> ignore

            at <- at + length

        sb.ToString()
