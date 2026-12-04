module Flap.Console.Tests.MarkupTests

open Xunit
open Flap.Console

let private e = "\u001b["
let private reset = "\u001b[0m"

let private spans (s: string) =
    match Markup.tryParse s with
    | Ok sp -> sp |> List.map (fun x -> x.Text, x.Style)
    | Error err -> failwith (Markup.describe err)

let private err (s: string) =
    match Markup.tryParse s with
    | Ok _ -> failwith "expected an error"
    | Error x -> x

let private st f = f Style.empty

// --- tags and combinations ---------------------------------------------------------------------

[<Fact>]
let ``plain text is one unstyled span`` () =
    Assert.Equal<(string * Style) list>([ "hello", Style.empty ], spans "hello")
    Assert.Equal<(string * Style) list>([], spans "")

[<Fact>]
let ``a tag styles its text and the close restores`` () =
    Assert.Equal<(string * Style) list>(
        [ "a ", Style.empty; "b", st Style.bold; " c", Style.empty ],
        spans "a [bold]b[/] c"
    )

[<Fact>]
let ``one tag combines attributes, colour and background`` () =
    let expected =
        Style.empty |> Style.bold |> Style.italic |> Style.fg Red |> Style.bg Blue

    Assert.Equal<(string * Style) list>([ "x", expected ], spans "[bold red on blue italic]x[/]")

[<Theory>]
[<InlineData("bold")>]
[<InlineData("dim")>]
[<InlineData("italic")>]
[<InlineData("underline")>]
[<InlineData("blink")>]
[<InlineData("inverse")>]
[<InlineData("strikethrough")>]
[<InlineData("hidden")>]
[<InlineData("overline")>]
let ``every attribute is a tag`` (name: string) =
    let expected =
        match name with
        | "bold" -> Style.bold Style.empty
        | "dim" -> Style.dim Style.empty
        | "italic" -> Style.italic Style.empty
        | "underline" -> Style.underline Style.empty
        | "blink" -> Style.blink Style.empty
        | "inverse" -> Style.inverse Style.empty
        | "strikethrough" -> Style.strikethrough Style.empty
        | "hidden" -> Style.hidden Style.empty
        | _ -> Style.overline Style.empty

    Assert.Equal<(string * Style) list>([ "x", expected ], spans ("[" + name + "]x[/]"))

[<Fact>]
let ``colours: names, bright, hex, short hex, ansi256 and case`` () =
    let fgOf t = (spans ("[" + t + "]x[/]")).Head |> snd |> fun s -> s.Fg
    Assert.Equal(Some Green, fgOf "green")
    Assert.Equal(Some Green, fgOf "GREEN")
    Assert.Equal(Some BrightRed, fgOf "bright-red")
    Assert.Equal(Some BrightBlack, fgOf "grey")
    Assert.Equal(Some(Rgb(255uy, 136uy, 0uy)), fgOf "#ff8800")
    Assert.Equal(Some(Rgb(255uy, 136uy, 0uy)), fgOf "#f80")
    Assert.Equal(Some(Ansi256 208uy), fgOf "ansi256:208")

[<Fact>]
let ``background accepts the same colour forms`` () =
    let bgOf t = (spans ("[" + t + "]x[/]")).Head |> snd |> fun s -> s.Bg
    Assert.Equal(Some Blue, bgOf "on blue")
    Assert.Equal(Some(Rgb(0uy, 0uy, 255uy)), bgOf "on #00f")
    Assert.Equal(Some(Ansi256 1uy), bgOf "red on ansi256:1")

[<Fact>]
let ``the last colour wins`` () =
    Assert.Equal<(string * Style) list>([ "x", st (Style.fg Blue) ], spans "[red blue]x[/]")

[<Fact>]
let ``extra whitespace in a tag is ignored`` () =
    Assert.Equal<(string * Style) list>(spans "[bold red]x[/]", spans "[  bold \t red ]x[/]")

// --- nesting -----------------------------------------------------------------------------------

[<Fact>]
let ``outer style is restored after an inner close`` () =
    Assert.Equal<(string * Style) list>(
        [ "a", st (Style.fg Red); "b", Style.empty |> Style.fg Red |> Style.bold; "c", st (Style.fg Red) ],
        spans "[red]a[bold]b[/]c[/]"
    )

[<Fact>]
let ``inner tags inherit outer attributes and override colours`` () =
    let outer = Style.empty |> Style.bold |> Style.fg Red
    let inner = Style.empty |> Style.bold |> Style.fg Blue |> Style.underline
    Assert.Equal<(string * Style) list>([ "a", outer; "b", inner; "c", outer ], spans "[bold red]a[blue underline]b[/]c[/]")

[<Fact>]
let ``nests arbitrarily deep`` () =
    let r = spans "[bold]1[italic]2[underline]3[dim]4[/]5[/]6[/]7[/]8"
    Assert.Equal<string list>([ "1"; "2"; "3"; "4"; "5"; "6"; "7"; "8" ], r |> List.map fst)
    Assert.Equal(Style.empty, snd r.[7])
    Assert.Equal(st Style.bold, snd r.[6])

[<Fact>]
let ``adjacent spans with the same style are merged`` () =
    Assert.Equal<(string * Style) list>([ "ab", Style.empty ], spans "a[bold][/]b")

// --- escaping ----------------------------------------------------------------------------------

[<Fact>]
let ``double brackets are literal brackets`` () =
    Assert.Equal<(string * Style) list>([ "[bold]", Style.empty ], spans "[[bold]]")
    Assert.Equal<(string * Style) list>([ "a[b]c", Style.empty ], spans "a[[b]]c")
    Assert.Equal<(string * Style) list>([ "[", Style.empty ], spans "[[")
    Assert.Equal<(string * Style) list>([ "]", Style.empty ], spans "]]")

[<Fact>]
let ``a literal bracket next to a real tag`` () =
    Assert.Equal<(string * Style) list>([ "[x", st Style.bold ], spans "[bold][[x[/]")

[<Fact>]
let ``escape doubles brackets`` () =
    Assert.Equal("[[bold]]x", Markup.escape "[bold]x")
    Assert.Equal("plain", Markup.escape "plain")
    Assert.Equal("", Markup.escape "")

[<Theory>]
[<InlineData("")>]
[<InlineData("plain")>]
[<InlineData("[")>]
[<InlineData("]")>]
[<InlineData("[]")>]
[<InlineData("][")>]
[<InlineData("[[")>]
[<InlineData("]]")>]
[<InlineData("[bold]x[/]")>]
[<InlineData("[[[]]]")>]
[<InlineData("a[b]]c[[d")>]
[<InlineData("[/]")>]
[<InlineData("name with [brackets] and [/] and [#zzz]")>]
let ``escape round-trips through strip and strict parse`` (s: string) =
    let escaped = Markup.escape s
    Assert.Equal(s, Markup.strip escaped)

    match Markup.tryParse escaped with
    | Ok sp -> Assert.Equal(s, sp |> List.map (fun x -> x.Text) |> String.concat "")
    | Error x -> failwith (Markup.describe x)

[<Fact>]
let ``escaped untrusted text cannot inject a tag`` () =
    let hostile = "[bold red]gotcha[/]"
    let m = "file [underline]" + Markup.escape hostile + "[/] ok"
    Assert.Equal("file " + Style.render (Style.underline Style.empty) hostile + " ok", Markup.render TrueColour m)
    Assert.Equal("file " + hostile + " ok", Markup.render NoColour m)

// --- errors: strict ----------------------------------------------------------------------------

[<Fact>]
let ``unknown tag`` () =
    Assert.Equal(UnknownTag("foo", 2), err "a [foo]x[/]")
    Assert.Equal(UnknownTag("nope", 0), err "[bold nope]x[/]")

[<Fact>]
let ``bad colour`` () =
    Assert.Equal(BadColour("#12345", 0), err "[#12345]x[/]")
    Assert.Equal(BadColour("on reed", 0), err "[on reed]x[/]")
    Assert.Equal(BadColour("on", 0), err "[on]x[/]")
    Assert.Equal(BadColour("ansi256:999", 0), err "[ansi256:999]x[/]")
    // bare hex is not a colour in markup
    Assert.Equal(UnknownTag("ff8800", 0), err "[ff8800]x[/]")

[<Fact>]
let ``empty tag`` () =
    Assert.Equal(EmptyTag 1, err "a[]b")
    Assert.Equal(EmptyTag 0, err "[  ]")

[<Fact>]
let ``unterminated tag`` () =
    Assert.Equal(UnterminatedTag 2, err "ab[bold")
    Assert.Equal(UnterminatedTag 0, err "[bold [red]x[/]")
    Assert.Equal(UnterminatedTag 3, err "abc[")

[<Fact>]
let ``unclosed tag`` () =
    Assert.Equal(UnclosedTag("bold", 2), err "a [bold]b")
    Assert.Equal(UnclosedTag("bold", 0), err "[bold][red]x[/]")
    Assert.Equal(UnclosedTag("red", 6), err "[bold][red]x")

[<Fact>]
let ``stray close`` () =
    Assert.Equal(StrayClose 1, err "a[/]b")
    Assert.Equal(StrayClose 10, err "[bold]x[/][/]")

[<Fact>]
let ``stray bracket`` () =
    Assert.Equal(StrayBracket 1, err "a]b")
    Assert.Equal(StrayBracket 6, err "[bold]]x[/]")

[<Fact>]
let ``describe mentions the problem and position`` () =
    Assert.Equal("unknown tag 'foo' at 5", Markup.describe (UnknownTag("foo", 5)))
    Assert.Contains("never closed", Markup.describe (UnclosedTag("bold", 0)))
    Assert.Contains("closes nothing", Markup.describe (StrayClose 3))

// --- errors: lenient ---------------------------------------------------------------------------

[<Theory>]
[<InlineData("a [foo]x[/]", "a [foo]x[/]")>]
[<InlineData("[#12345]x", "[#12345]x")>]
[<InlineData("[on reed]x", "[on reed]x")>]
[<InlineData("a[]b", "a[]b")>]
[<InlineData("ab[bold", "ab[bold")>]
[<InlineData("abc[", "abc[")>]
[<InlineData("a[/]b", "a[/]b")>]
[<InlineData("a]b", "a]b")>]
let ``lenient parse keeps invalid constructs as literal text`` (input: string, expected: string) =
    Assert.Equal(expected, Markup.strip input)
    Assert.Equal(expected, Markup.render NoColour input)

[<Fact>]
let ``lenient: an invalid tag does not affect the style and valid tags still work`` () =
    let r = Markup.parse "[foo][bold]x[/]"
    Assert.Equal<(string * Style) list>([ "[foo]", Style.empty; "x", st Style.bold ], r |> List.map (fun s -> s.Text, s.Style))
    // a bad tag mixed with good words is wholly literal
    Assert.Equal("[bold nope]x", Markup.strip "[bold nope]x")

[<Fact>]
let ``lenient: an unclosed tag applies to the end`` () =
    Assert.Equal<(string * Style) list>(
        [ "a", Style.empty; "b", st Style.bold ],
        Markup.parse "a[bold]b" |> List.map (fun s -> s.Text, s.Style)
    )

[<Fact>]
let ``lenient parse never throws`` () =
    for s in [ "["; "]"; "[/"; "[]["; "[[["; "]]]"; "[/][/]"; "[bold][bold][/]"; "[on"; "[on ]" ] do
        Markup.parse s |> ignore
        Markup.render Colour16 s |> ignore

// --- render: colour off, downgrade -------------------------------------------------------------

[<Fact>]
let ``render at true colour matches Style.render`` () =
    let expected = Style.render (Style.empty |> Style.bold |> Style.fg Red) "Error:" + " file " + Style.render (Style.underline Style.empty) "x" + " not found"
    Assert.Equal(expected, Markup.render TrueColour "[bold red]Error:[/] file [underline]x[/] not found")

[<Fact>]
let ``render at no colour is plain text`` () =
    Assert.Equal("Error: file x not found", Markup.render NoColour "[bold red]Error:[/] file [underline]x[/] not found")

[<Fact>]
let ``render downgrades colours to the level`` () =
    Assert.Equal(e + "38;5;208mx" + reset, Markup.render Colour256 "[#ff8800]x[/]")
    Assert.Equal(e + "33mx" + reset, Markup.render Colour16 "[#ff8800]x[/]")
    Assert.Equal(e + "43mx" + reset, Markup.render Colour16 "[on #ff8800]x[/]")
    Assert.Equal(e + "38;2;255;136;0mx" + reset, Markup.render TrueColour "[#ff8800]x[/]")

[<Fact>]
let ``render keeps the outer style on inner text`` () =
    let r = Markup.render TrueColour "[red]a[bold]b[/]c[/]"
    Assert.Equal(e + "31ma" + reset + e + "1;31mb" + reset + e + "31mc" + reset, r)

[<Fact>]
let ``text without markup is unchanged`` () =
    Assert.Equal("hello", Markup.render TrueColour "hello")

[<Fact>]
let ``tryRender returns an error for invalid markup`` () =
    Assert.Equal(Error(UnknownTag("foo", 0)), Markup.tryRender TrueColour "[foo]")
    Assert.Equal(Ok "x", Markup.tryRender NoColour "[bold]x[/]")

// --- strip and width ---------------------------------------------------------------------------

[<Fact>]
let ``strip removes tags and resolves escapes`` () =
    Assert.Equal("Error: file [x] not found", Markup.strip "[bold red]Error:[/] file [[[underline]x[/]]] not found")

[<Fact>]
let ``width ignores tags`` () =
    Assert.Equal(5, Markup.width "[bold red]hello[/]")
    Assert.Equal(7, Markup.width "[bold]ab[/] [[cd]]")
    Assert.Equal(0, Markup.width "[bold][/]")

[<Fact>]
let ``width counts wide characters`` () =
    Assert.Equal(4, Markup.width "[red]日本[/]")

[<Fact>]
let ``width of rendered output with Width.display agrees`` () =
    let m = "[bold red]Error:[/] file [underline]x[/]"
    Assert.Equal(Markup.width m, Width.display (Markup.render TrueColour m))

// --- named closers -----------------------------------------------------------------------------

[<Fact>]
let ``a named close matches the innermost tag`` () =
    Assert.Equal<(string * Style) list>(
        [ "a", st Style.bold; "b", Style.empty ],
        spans "[bold]a[/bold]b"
    )

[<Fact>]
let ``a named close ignores order, case and spacing`` () =
    Assert.Equal<(string * Style) list>(spans "[bold red]a[/]b", spans "[bold red]a[/ RED   bold ]b")
    Assert.Equal<(string * Style) list>(spans "[bold red on blue]a[/]b", spans "[bold red on blue]a[/on blue red bold]b")

[<Fact>]
let ``named and bare closes mix`` () =
    Assert.Equal<(string * Style) list>(
        [ "a", st Style.bold
          "b", Style.empty |> Style.bold |> Style.fg Red
          "c", st Style.bold
          "d", Style.empty ],
        spans "[bold]a[red]b[/red]c[/]d"
    )

[<Fact>]
let ``a named close must match the innermost tag, not an outer one`` () =
    Assert.Equal(MismatchedClose("red", "bold", 12), err "[bold][red]x[/bold][/]")

[<Fact>]
let ``a named close needs all the words`` () =
    Assert.Equal(MismatchedClose("bold red", "bold", 11), err "[bold red]x[/bold]")
    Assert.Equal(MismatchedClose("bold", "bold red", 7), err "[bold]x[/bold red]")

[<Fact>]
let ``a named close with nothing open is a stray close`` () =
    Assert.Equal(StrayClose 1, err "a[/bold]b")

[<Fact>]
let ``a close with only spaces closes like a bare one`` () =
    Assert.Equal<(string * Style) list>(spans "[bold]a[/]b", spans "[bold]a[/  ]b")

[<Fact>]
let ``lenient: a mismatched named close stays literal and the tag stays open`` () =
    let r = Markup.parse "[bold][red]x[/bold]y[/]z" |> List.map (fun s -> s.Text, s.Style)
    Assert.Equal<(string * Style) list>(
        [ "x[/bold]y", Style.empty |> Style.bold |> Style.fg Red; "z", st Style.bold ],
        r
    )

[<Fact>]
let ``describe a mismatched close`` () =
    Assert.Equal("[/bold] at 3 does not match the open tag 'red'", Markup.describe (MismatchedClose("red", "bold", 3)))

// --- wrap --------------------------------------------------------------------------------------

[<Fact>]
let ``wrap without colour equals wrapping the stripped text`` () =
    let m = "[bold]one two[/] three [red]four five six[/]"
    Assert.Equal<string list>(Width.wrap 10 (Markup.strip m), Markup.wrap NoColour 10 m)

[<Fact>]
let ``wrap carries a style across line breaks`` () =
    let lines = Markup.wrap TrueColour 9 "[red]aaaa bbbb cccc dddd[/]"
    Assert.Equal<string list>([ "aaaa bbbb"; "cccc dddd" ], lines |> List.map Width.stripAnsi)
    // every line is styled on its own and ends with a reset, so no line leaks its style
    for l in lines do
        Assert.StartsWith(e + "31m", l)
        Assert.EndsWith(reset, l)

[<Fact>]
let ``wrap does not count tags towards the width`` () =
    let lines = Markup.wrap Colour16 5 "[bold red]ab[/] [underline]cd[/] ef"
    Assert.Equal<string list>([ "ab cd"; "ef" ], lines |> List.map Width.stripAnsi)

[<Fact>]
let ``wrapIndented indents later lines with plain text`` () =
    let lines = Markup.wrapIndented NoColour "- " "  " 8 "[bold]aaa bbb ccc[/]"
    Assert.Equal<string list>([ "- aaa"; "  bbb"; "  ccc" ], lines)

// --- markup in spinner messages, progress labels and table cells (render first) ----------------

let private termAt (level: ColourLevel) : Terminal =
    { Write = ignore
      Width = fun () -> 80
      IsTty = true
      SupportsColour = (level <> NoColour)
      ColourLevel = level }

[<Fact>]
let ``Terminal.markup renders for the terminal's level`` () =
    Assert.Equal("[1mx[0m".Replace("[", e), Terminal.markup (termAt TrueColour) "[bold]x[/]")
    Assert.Equal("x", Terminal.markup (termAt NoColour) "[bold]x[/]")

[<Fact>]
let ``a marked-up spinner message is shortened by display width`` () =
    let msg = Terminal.markup (termAt TrueColour) "[cyan]Fetching[/] [bold]the data[/]"
    let line = Driver.frameLine 14 "|" msg
    // 14 columns: "| " plus 11 for the message, the last of which is the ellipsis
    Assert.Equal("\r| Fetching t…", Width.stripAnsi line)

[<Fact>]
let ``a marked-up progress label keeps the bar at the requested width`` () =
    let label = Terminal.markup (termAt TrueColour) "[bold]Build[/]"
    let bar = Progress.render (Progress.bar |> Progress.withLabel label) 0.5 40
    Assert.Equal(Width.display (Progress.render (Progress.bar |> Progress.withLabel "Build") 0.5 40), Width.display bar)

[<Fact>]
let ``marked-up table cells align by display width`` () =
    let t =
        Table.empty
        |> Table.column "Name"
        |> Table.column "State"
        |> Table.row [ "api"; Markup.render TrueColour "[green]up[/]" ]
        |> Table.row [ "db"; Markup.render TrueColour "[bold red]down[/]" ]

    let plain =
        Table.empty
        |> Table.column "Name"
        |> Table.column "State"
        |> Table.row [ "api"; "up" ]
        |> Table.row [ "db"; "down" ]

    Assert.Equal(Table.render plain 80, Width.stripAnsi (Table.render t 80))
