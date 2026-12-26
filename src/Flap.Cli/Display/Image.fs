/// `flap image`: a PNG on the terminal, with the Kitty graphics protocol where the terminal has it and in half-block
/// characters where it does not, optionally in a frame. Without colour (a pipe, `NO_COLOR`) it is one line naming
/// the image, so no escape sequences reach a file.
module Flap.Cli.Display.ImageCmd

open System
open Flap
open Flap.Console
open Flap.Cli
open Flap.Cli.Image

let private fileArg : ArgKey<string> =
    Arg.create "file"
    |> Arg.positional 1
    |> Arg.valueName "FILE"
    |> Arg.help "The PNG image (default: read it from stdin)"
    |> Arg.typed Value.string

let private heightArg : ArgKey<int> =
    Arg.create "height"
    |> Arg.long "height"
    |> Arg.valueName "N"
    |> Arg.validate (fun v ->
        match Int32.TryParse v with
        | true, n when n >= 1 -> Ok()
        | _ -> Error "must be a whole number of at least 1")
    |> Arg.help "The most rows the image takes, without the frame (default: what fits the screen)"
    |> Arg.typed Value.int

let private borderArg : ArgKey<string> =
    Arg.create "border"
    |> Arg.long "border"
    |> Arg.valueName "NAME"
    |> Arg.possibleValues [ "rounded"; "heavy"; "double"; "minimal"; "horizontal" ]
    |> Arg.help "Draw a frame around the image (default: none)"
    |> Arg.typed Value.string

let private paddingArg : ArgKey<int> =
    Arg.create "padding"
    |> Arg.long "padding"
    |> Arg.valueName "N"
    |> Arg.help "Spaces on each side of the image, inside the frame (default: 0)"
    |> Arg.typed Value.int

let private protocolArg : ArgKey<string> =
    Arg.create "protocol"
    |> Arg.long "protocol"
    |> Arg.valueName "NAME"
    |> Arg.possibleValues [ "auto"; "kitty"; "blocks" ]
    |> Arg.help "How to draw: auto (default) asks the terminal, kitty is for Kitty graphics even when they are not detected or stdout is a pipe, blocks is for half-block characters"
    |> Arg.typed Value.string

// ---- choosing -------------------------------------------------------------------------------------------------

/// What the terminal on stdout says it can draw, or `None` when it is not asked: stdout is no terminal, nobody is
/// there (`CI`), or a multiplexer would answer in its place.
let private ask (ports: Ports) (s: Screen) : Reply option =
    if s.Out.IsTty && not (Ask.isCi ports.Env) && not (Graphics.isMultiplexed ports.Env) then
        ports.AskTerminal Graphics.query Graphics.isComplete |> Option.map Graphics.parse
    else
        None

/// How to draw, and the cell size to work out the image's size with. `None` for the line of text.
let private choose (ports: Ports) (s: Screen) (wanted: string option) : (Protocol * (int * int)) option =
    let cellOf (reply: Reply option) =
        reply |> Option.bind (fun r -> r.Cell) |> Option.defaultValue Graphics.defaultCell

    let canBlocks = s.Out.ColourLevel <> NoColour && s.Out.Glyphs = GlyphSet.Unicode

    match wanted with
    | Some "kitty" -> Some(Protocol.Kitty, cellOf (ask ports s))
    | _ when not canBlocks -> None
    | Some "blocks" -> Some(Protocol.Blocks, Graphics.defaultCell)
    | _ ->
        let reply = ask ports s

        let kitty =
            match reply with
            | Some r when r.Kitty || r.Complete -> r.Kitty
            | _ ->
                s.Out.IsTty
                && not ports.IsWindows
                && not (Graphics.isMultiplexed ports.Env)
                && Graphics.isKittyByName ports.Env

        Some((if kitty then Protocol.Kitty else Protocol.Blocks), cellOf reply)

// ---- drawing --------------------------------------------------------------------------------------------------

/// The frame and padding around the image, and the room they take.
type private Frame =
    { /// Draws them around the lines of the image.
      Around: string list -> string
      Left: int
      Right: int
      Top: int
      Bottom: int }

let private frameOf (s: Screen) (border: string option) (padding: int) : Frame =
    let width = s.Out.Width()

    match border with
    | None ->
        { Around = fun lines -> String.concat "\n" lines |> Block.margin 0 0 0 padding
          Left = padding
          Right = padding
          Top = 0
          Bottom = 0 }
    | Some name ->
        let border = Text.borderOf name
        let chars = Border.chars border

        { Around =
            fun lines ->
                let box =
                    Panel.create (String.concat "\n" lines)
                    |> Panel.border border
                    |> Panel.padding 0 padding
                    |> Panel.noWrap
                    |> Panel.forGlyphs s.Out.Glyphs

                Panel.renderThemed s.Out.Theme s.Out.ColourLevel box width
          Left = Width.display chars.VLeft + padding
          Right = Width.display chars.VRight + padding
          Top = (if chars.Top.IsSome then 1 else 0)
          Bottom = (if chars.Bottom.IsSome then 1 else 0) }

/// Moves the cursor `n` cells (nothing for 0, which a terminal would take as 1).
let private move (n: int) (direction: string) : string =
    if n = 0 then "" else "\u001b[" + string n + direction

/// An image that the terminal draws over `cols` by `rows` cells from the cursor. The frame goes first, around blank
/// cells, so the screen has scrolled as far as it will and the rows are there; then the cursor goes back up into it,
/// `image` draws and leaves the cursor in place, and the cursor returns to the line below.
let private placed (frame: Frame) (cols: int) (rows: int) (image: string) : string =
    let up = rows + frame.Bottom

    frame.Around(List.replicate rows (String.replicate cols " "))
    + "\n"
    + move up "A"
    + move frame.Left "C"
    + image
    + move up "B"
    + "\r"

let private draw (ports: Ports) (ctx: Context) (name: string option) (png: byte[]) : Result<unit, string> =
    Png.size png
    |> Result.bind (fun (width, height) ->
        let s = Env.ofContext ports ctx

        match choose ports s (Context.tryGet protocolArg ctx) with
        | None ->
            let label = match name with Some n -> Link.sanitiseText n + " " | None -> ""
            s.Out.Write("[image: " + label + string width + "x" + string height + "]\n")
            Ok()
        | Some(protocol, cell) ->
            let frame = frameOf s (Context.tryGet borderArg ctx) (max 0 (Context.tryGet paddingArg ctx |> Option.defaultValue 0))
            let maxCols = max 1 (s.Out.Width() - frame.Left - frame.Right)

            // On a terminal it all has to be in view, with the line below, for the cursor to go back up to its top.
            let onScreen =
                if s.Out.IsTty then max 1 (s.Out.Height() - frame.Top - frame.Bottom - 1) else Int32.MaxValue

            let maxRows = min onScreen (Context.tryGet heightArg ctx |> Option.defaultValue Int32.MaxValue)
            let cols, rows = Graphics.fit cell (maxCols, maxRows) (width, height)

            match protocol with
            | Protocol.Kitty ->
                s.Out.Write(placed frame cols rows (Kitty.draw cols rows png))
                Ok()
            | Protocol.Blocks ->
                Png.decode png
                |> Result.map (fun image ->
                    s.Out.Write(frame.Around(Blocks.draw s.Out.ColourLevel cols rows image) + "\n")))

// ---- image [FILE] ---------------------------------------------------------------------------------------------

/// The `image` command, registered on the root.
let command (ports: Ports) : Command =
    Command.create "image"
    |> Command.about "Draw a PNG image, with Kitty graphics where the terminal has them"
    |> Command.argKey fileArg
    |> Command.argKey heightArg
    |> Command.argKey borderArg
    |> Command.argKey paddingArg
    |> Command.argKey protocolArg
    |> Command.handlerResult (fun ctx ->
        match Context.tryGet fileArg ctx with
        | None when ports.StdinTty ->
            Error(HandlerError.fail "no image: give FILE or pipe a PNG on stdin" |> HandlerError.withCode ExitCode.usage)
        | file ->
            ports.ReadBytes file
            |> Result.bind (draw ports ctx (file |> Option.map (fun f -> IO.Path.GetFileName f)))
            |> Result.map (fun () -> ExitCode.ok)
            |> Result.mapError (fun reason -> HandlerError.fail (Link.sanitiseText (defaultArg file "stdin") + ": " + reason)))
