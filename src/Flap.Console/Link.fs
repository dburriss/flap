namespace Flap.Console

open System.Text

/// A hyperlink: a target and the text shown for it. Build one with `Link.create`, which makes both safe to
/// write to a terminal.
type Link =
    {
        /// The target, already checked and percent-encoded by `Link.tryUrl`. Empty when the URL was rejected.
        Url: string
        /// The text shown, with control characters removed.
        Text: string
    }

/// Hyperlinks (OSC 8): checking URLs and text so a link can never inject escape sequences, the escape
/// sequences themselves, and the plain-text fallback for terminals without support. Pure. To style a link,
/// see `Style.link`; to decide whether the terminal supports links, see `Capability.supportsLinks`.
module Link =

    /// The longest URL (after percent-encoding) that is accepted. Some terminals ignore longer ones.
    let maxUrlLength = 2000

    /// C0 controls (including ESC, BEL and newline), DEL and C1 controls (U+0080 to U+009F, which include the
    /// 8-bit CSI, OSC and ST).
    let private isControl (c: char) =
        let n = int c
        n < 0x20 || n = 0x7F || (n >= 0x80 && n <= 0x9F)

    let private hex = "0123456789ABCDEF"

    let private pct (sb: StringBuilder) (b: int) =
        sb.Append('%').Append(hex.[b >>> 4]).Append(hex.[b &&& 15]) |> ignore

    // Appends the UTF-8 bytes of a code point, percent-encoded. Written by hand: no System.Text.Encoding.
    let private encodeCodePoint (sb: StringBuilder) (cp: int) =
        if cp < 0x80 then
            pct sb cp
        elif cp < 0x800 then
            pct sb (0xC0 ||| (cp >>> 6))
            pct sb (0x80 ||| (cp &&& 0x3F))
        elif cp < 0x10000 then
            pct sb (0xE0 ||| (cp >>> 12))
            pct sb (0x80 ||| ((cp >>> 6) &&& 0x3F))
            pct sb (0x80 ||| (cp &&& 0x3F))
        else
            pct sb (0xF0 ||| (cp >>> 18))
            pct sb (0x80 ||| ((cp >>> 12) &&& 0x3F))
            pct sb (0x80 ||| ((cp >>> 6) &&& 0x3F))
            pct sb (0x80 ||| (cp &&& 0x3F))

    /// The URL as it is written into an OSC 8 sequence, or `None` when it must not be used: it is empty, longer
    /// than `maxUrlLength`, or contains a control character (C0, DEL or C1), which could end the sequence early
    /// and inject others. Spaces and non-ASCII characters are percent-encoded (UTF-8), as OSC 8 requires.
    let tryUrl (url: string) : string option =
        if isNull url || url.Trim() = "" then
            None
        elif url |> Seq.exists isControl then
            None
        else
            let sb = StringBuilder()
            let n = url.Length
            let mutable i = 0

            while i < n do
                let c = url.[i]
                let ci = int c

                if ci > 0x20 && ci < 0x7F then
                    sb.Append c |> ignore
                    i <- i + 1
                elif ci >= 0xD800 && ci <= 0xDBFF && i + 1 < n && int url.[i + 1] >= 0xDC00 && int url.[i + 1] <= 0xDFFF then
                    encodeCodePoint sb (0x10000 + ((ci - 0xD800) <<< 10) + (int url.[i + 1] - 0xDC00))
                    i <- i + 2
                else
                    encodeCodePoint sb ci
                    i <- i + 1

            if sb.Length > maxUrlLength then None else Some(sb.ToString())

    /// The text with every control character removed (C0, DEL, C1: escape sequences, newlines, tabs).
    let sanitiseText (text: string) : string =
        if isNull text then "" else text |> String.filter (fun c -> not (isControl c))

    /// A link with a safe URL and text. A URL that is rejected (see `tryUrl`) gives a link with an empty `Url`,
    /// which renders as plain text.
    let create (url: string) (text: string) : Link =
        { Url = tryUrl url |> Option.defaultValue ""
          Text = sanitiseText text }

    /// A link whose text is its URL.
    let ofUrl (url: string) : Link = create url url

    /// The escape sequence that starts a link to `url`: `ESC ] 8 ; ; url ESC \`. `url` must come from `tryUrl`.
    let openSeq (url: string) : string = "\u001b]8;;" + url + "\u001b\\"

    /// The escape sequence that ends a link: `ESC ] 8 ; ; ESC \`.
    let closeSeq : string = "\u001b]8;;\u001b\\"

    /// What to show where links are not supported: the text, or `text (url)` when the two differ. A link
    /// with no text shows its URL; a link with a rejected URL shows its text only.
    let fallback (link: Link) : string =
        if link.Url = "" then link.Text
        elif link.Text = "" || link.Text = link.Url then link.Url
        else link.Text + " (" + link.Url + ")"

    /// The link as a terminal shows it: OSC 8 around the text when `enabled`, otherwise `fallback`. Unstyled;
    /// for a styled link use `Style.link` and `Style.renderFor`.
    let render (enabled: bool) (link: Link) : string =
        if enabled && link.Url <> "" then
            openSeq link.Url + (if link.Text = "" then link.Url else link.Text) + closeSeq
        else
            fallback link
