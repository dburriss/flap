module Flap.Console.Tests.WidthClusterTests

open Xunit
open Flap.Console

let private esc = "\u001b"
let private osc8 (url: string) (text: string) = esc + "]8;;" + url + esc + "\\" + text + esc + "]8;;" + esc + "\\"

// Built from code points so the table says exactly what is measured.
let private cps (xs: int list) = xs |> List.map System.Char.ConvertFromUtf32 |> String.concat ""

let private womanTechnologist = cps [ 0x1F469; 0x200D; 0x1F4BB ] // 👩‍💻
let private family = cps [ 0x1F468; 0x200D; 0x1F469; 0x200D; 0x1F467; 0x200D; 0x1F466 ] // 👨‍👩‍👧‍👦
let private flagNl = cps [ 0x1F1F3; 0x1F1F1 ] // 🇳🇱
let private flagDe = cps [ 0x1F1E9; 0x1F1EA ] // 🇩🇪
let private thumbsMedium = cps [ 0x1F44D; 0x1F3FD ] // 👍🏽
let private waving = cps [ 0x1F44B ] // 👋
let private smileText = cps [ 0x263A ] // ☺
let private smileEmoji = cps [ 0x263A; 0xFE0F ] // ☺️
let private smileForcedText = cps [ 0x263A; 0xFE0E ] // ☺︎
let private heartEmoji = cps [ 0x2764; 0xFE0F ] // ❤️
let private eAcute = cps [ 0x65; 0x301 ] // é as e + U+0301
let private keycap = cps [ 0x31; 0xFE0F; 0x20E3 ] // 1️⃣
let private flagEngland = cps [ 0x1F3F4; 0xE0067; 0xE0062; 0xE0065; 0xE006E; 0xE0067; 0xE007F ] // 🏴󠁧󠁢󠁥󠁮󠁧󠁿
let private hangulJamo = cps [ 0x1112; 0x1161; 0x11AB ] // 한 as conjoining jamo
let private devanagariKssi = cps [ 0x915; 0x94D; 0x937 ] // क्ष

let private cases : (string * string * int) list =
    [ "empty", "", 0
      "ASCII", "hello world", 11
      "ASCII with tab and bell", "a\tb\u0007c", 3
      "CJK", "日本語", 6
      "fullwidth latin", "ＡＢ", 4
      "Hangul syllable", "한글", 4
      "Hangul conjoining jamo are one syllable", hangulJamo, 2
      "simple emoji (default emoji presentation)", "✅ ⭐ ⚡", 8
      "emoji outside the BMP", "🙂🚀", 4
      "ZWJ sequence: woman technologist", womanTechnologist, 2
      "ZWJ sequence: family of four", family, 2
      "ZWJ sequence repeated", womanTechnologist + womanTechnologist, 4
      "regional indicator flag", flagNl, 2
      "two flags", flagNl + flagDe, 4
      "lone regional indicator", cps [ 0x1F1F3 ], 2
      "three regional indicators", cps [ 0x1F1F3; 0x1F1F1; 0x1F1E9 ], 4
      "subdivision flag with tag characters", flagEngland, 2
      "skin tone modifier", thumbsMedium, 2
      "skin tone after a text-default base", cps [ 0x261D; 0x1F3FD ], 2
      "text-default symbol", smileText, 1
      "VS16 makes it an emoji", smileEmoji, 2
      "VS15 keeps it text", smileForcedText, 1
      "VS15 makes a wide emoji one column", cps [ 0x231A; 0xFE0E ], 1
      "VS16 on a heart", heartEmoji, 2
      "VS16 on a character without an emoji form", "a️", 1
      "keycap sequence", keycap, 2
      "combining acute", eAcute, 1
      "stacked combining marks", cps [ 0x65; 0x301; 0x302; 0x323 ], 1
      "precomposed é", "é", 1
      "orphan combining mark", cps [ 0x301 ], 0
      "Devanagari conjunct", devanagariKssi, 1
      "zero width space", "a​b", 2
      "zero width joiner alone", "a‍b", 2
      "word joiner and BOM", "a⁠b﻿c", 3
      "soft hyphen", "a­b", 3
      "C0 and C1 controls", "a\u0001\u001F\u007F\u0085b", 2
      "CRLF", "a\r\nb", 2
      "ANSI colour", esc + "[1;31m" + "red" + esc + "[0m", 3
      "ANSI around emoji", esc + "[32m" + womanTechnologist + esc + "[0m", 2
      "OSC 8 link, BEL terminated", esc + "]8;;https://x.io\u0007link" + esc + "]8;;\u0007", 4
      "OSC 8 link around wide text", osc8 "https://x.io" "日本", 4
      "escape between a base and its mark", "e" + esc + "[0m" + cps [ 0x301 ], 1
      "mixed", "ab日" + womanTechnologist + eAcute + flagNl + "!", 2 + 2 + 2 + 1 + 2 + 1 ]

[<Fact>]
let ``display of tricky strings`` () =
    for (name, text, expected) in cases do
        Assert.True((Width.display text = expected), sprintf "%s: expected %d but got %d" name expected (Width.display text))

[<Fact>]
let ``display is the sum of its clusters`` () =
    // The invariant truncation and wrapping depend on: cutting between clusters never changes the total.
    for (name, text, _) in cases do
        let sum = Width.graphemes text |> List.sumBy Width.display
        Assert.True((sum = Width.display text), sprintf "%s: clusters sum to %d, whole is %d" name sum (Width.display text))

[<Fact>]
let ``graphemes keeps a cluster whole`` () =
    Assert.Equal<string list>([ womanTechnologist ], Width.graphemes womanTechnologist)
    Assert.Equal<string list>([ family ], Width.graphemes family)
    Assert.Equal<string list>([ flagNl; flagDe ], Width.graphemes (flagNl + flagDe))
    Assert.Equal<string list>([ thumbsMedium; "a" ], Width.graphemes (thumbsMedium + "a"))
    Assert.Equal<string list>([ "a"; eAcute; "b" ], Width.graphemes ("a" + eAcute + "b"))
    Assert.Equal<string list>([ hangulJamo ], Width.graphemes hangulJamo)
    Assert.Equal<string list>([ keycap ], Width.graphemes keycap)
    Assert.Equal<string list>([ flagEngland ], Width.graphemes flagEngland)
    Assert.Equal<string list>([ devanagariKssi ], Width.graphemes devanagariKssi)

[<Fact>]
let ``graphemes splits where UAX 29 does`` () =
    Assert.Equal<string list>([ "a"; "b" ], Width.graphemes "ab")
    Assert.Equal<string list>([ "\r\n" ], Width.graphemes "\r\n")
    Assert.Equal<string list>([ "\n"; "\r" ], Width.graphemes "\n\r")
    // an odd regional indicator count leaves one over
    Assert.Equal<string list>([ flagNl; cps [ 0x1F1E9 ] ], Width.graphemes (flagNl + cps [ 0x1F1E9 ]))
    // a ZWJ between non-pictographs does not join
    Assert.Equal<string list>([ "a‍"; "b" ], Width.graphemes "a‍b")
    // two emoji side by side are two clusters
    Assert.Equal<string list>([ waving; waving ], Width.graphemes (waving + waving))

[<Fact>]
let ``graphemes returns escapes whole and joins back to the input`` () =
    let text = osc8 "https://x.io" "ab" + esc + "[1m" + womanTechnologist
    let parts = Width.graphemes text
    Assert.Equal(text, String.concat "" parts)
    Assert.Contains(esc + "[1m", parts)
    Assert.Contains(womanTechnologist, parts)

[<Fact>]
let ``a lone surrogate does not throw`` () =
    Assert.Equal(1, Width.display "\uD83D")
    Assert.Equal(1, Width.display "\uDE00")
    Assert.Equal(3, Width.display ("a\uD83Db"))

[<Fact>]
let ``East Asian Ambiguous characters follow the setting`` () =
    // ° ± Ω ─ are Ambiguous: one column by default, two for an East Asian terminal
    Assert.Equal(4, Width.displayAmbiguous false "°±Ω─")
    Assert.Equal(8, Width.displayAmbiguous true "°±Ω─")
    // other characters do not change
    Assert.Equal(1, Width.displayAmbiguous true "a")
    Assert.Equal(2, Width.displayAmbiguous true "日")
    Assert.Equal(2, Width.displayAmbiguous true womanTechnologist)
    Assert.Equal(1, Width.displayAmbiguous true eAcute)

[<Fact>]
let ``text that was measured correctly before is unchanged`` () =
    // ASCII, CJK and simple emoji keep their widths
    Assert.Equal(10, Width.display "0123456789")
    Assert.Equal(6, Width.display "日本語")
    Assert.Equal(2, Width.display "🙂")
    Assert.Equal(2, Width.display "✅")
    Assert.Equal(1, Width.display "─")
    Assert.Equal(1, Width.display "…")
    Assert.Equal(1, Width.display "│")
