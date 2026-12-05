/// The one place tests build a `Terminal` record, so a new field on it needs adding here only.
module TestTerminal

open Flap.Console

/// A terminal that sends writes to `write`, `width` columns wide, at `level` (`SupportsColour` follows it).
let make (write: string -> unit) (width: int) (isTty: bool) (level: ColourLevel) : Terminal =
    { Write = write
      Width = fun () -> width
      Height = fun () -> 24
      OnResize = Terminal.noResize
      IsTty = isTty
      SupportsColour = (level <> NoColour)
      ColourLevel = level
      Links = false
      Glyphs = GlyphSet.Unicode
      Theme = Theme.defaultTheme }
