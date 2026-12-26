namespace Flap.Cli.Image

open System

/// How an image is put on the terminal.
[<RequireQualifiedAccess>]
type Protocol =
    /// The Kitty graphics protocol: the terminal decodes and scales the PNG (Kitty, Ghostty, WezTerm, Konsole).
    | Kitty
    /// Half-block characters, two pixels in a cell: any terminal with colour.
    | Blocks

/// What a terminal said to `Graphics.query`.
type Reply =
    { /// Whether it answered to the end. When not, what is missing is unknown rather than unsupported.
      Complete: bool
      /// Whether it draws Kitty graphics.
      Kitty: bool
      /// The width and height of a cell in pixels, when it said.
      Cell: (int * int) option }

/// What the terminal can draw, and how large. Pure: `Ports.AskTerminal` does the asking.
module Graphics =

    /// The cell size assumed when the terminal does not say: half as wide as tall, as most fonts are.
    let defaultCell = 8, 16

    /// Three questions in one write: can you draw a Kitty image (`a=q` checks it without drawing), how large is a
    /// cell (`CSI 16 t`), and what are you (DA1, `CSI c`). Nearly every terminal answers the last, and answers come
    /// in order, so that one marks the end and a terminal that ignores the others costs no waiting. (Sixel support
    /// is attribute 4 of the DA1 answer.)
    let query = "\u001b_Gi=31,s=1,v=1,a=q,t=d,f=24;AAAA\u001b\\\u001b[16t\u001b[c"

    // The text between each `start` and the first character after it that `isEnd`.
    let private between (start: string) (isEnd: char -> bool) (text: string) : (string * char) list =
        let rec go (from: int) acc =
            match text.IndexOf(start, from, StringComparison.Ordinal) with
            | -1 -> List.rev acc
            | i ->
                let body = i + start.Length
                let mutable j = body

                while j < text.Length && not (isEnd text.[j]) do
                    j <- j + 1

                if j = text.Length then List.rev acc else go j ((text.Substring(body, j - body), text.[j]) :: acc)

        go 0 []

    let private isFinal (c: char) = c >= '@' && c <= '~'

    /// Whether the answer to the last question has arrived whole (`ESC [ ? ... c`).
    let isComplete (reply: string) : bool =
        between "\u001b[?" isFinal reply |> List.exists (fun (_, final) -> final = 'c')

    /// Read what came back. Anything else in it (a key typed meanwhile) is passed over.
    let parse (reply: string) : Reply =
        let kitty =
            between "\u001b_G" (fun c -> c = '\u001b') reply
            |> List.exists (fun (body, _) ->
                match body.Split(';', 2) with
                | [| keys; "OK" |] -> keys.Split ',' |> Array.contains "i=31"
                | _ -> false)

        let cell =
            between "\u001b[6;" isFinal reply
            |> List.tryPick (fun (body, final) ->
                match final, body.Split ';' with
                | 't', [| h; w |] ->
                    match Int32.TryParse h, Int32.TryParse w with
                    | (true, h), (true, w) when h > 0 && w > 0 -> Some(w, h)
                    | _ -> None
                | _ -> None)

        { Complete = isComplete reply
          Kitty = kitty
          Cell = cell }

    let private lower (value: string option) : string = (defaultArg value "").Trim().ToLowerInvariant()

    /// Whether a multiplexer (tmux, screen, Zellij) is between the program and the terminal. It answers for itself
    /// and does not pass images on.
    let isMultiplexed (env: string -> string option) : bool =
        let term = lower (env "TERM")

        (env "TMUX").IsSome
        || (env "STY").IsSome
        || (env "ZELLIJ").IsSome
        || term.StartsWith("tmux", StringComparison.Ordinal)
        || term.StartsWith("screen", StringComparison.Ordinal)

    /// Whether the environment names a terminal that draws Kitty graphics: for when it could not be asked or did
    /// not answer.
    let isKittyByName (env: string -> string option) : bool =
        let term = lower (env "TERM")
        let program = lower (env "TERM_PROGRAM")

        (env "KITTY_WINDOW_ID").IsSome
        || term = "xterm-kitty"
        || term = "xterm-ghostty"
        || program = "ghostty"
        || program = "wezterm"

    /// The columns and rows for an image of `width` by `height` pixels: its own size, or smaller to fit `maxCols`
    /// and `maxRows`, in proportion to within half a cell. Never larger than its own size, and at least one cell.
    let fit (cellWidth: int, cellHeight: int) (maxCols: int, maxRows: int) (width: int, height: int) : int * int =
        let cols = float width / float cellWidth
        let rows = float height / float cellHeight
        let scale = min 1.0 (min (float maxCols / cols) (float maxRows / rows))
        let whole (limit: int) (n: float) = max 1 (min limit (int (Math.Round(n * scale, MidpointRounding.AwayFromZero))))
        whole maxCols cols, whole maxRows rows
