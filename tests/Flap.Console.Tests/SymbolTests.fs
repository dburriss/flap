module Flap.Console.Tests.SymbolTests

open Xunit
open Flap.Console
open Flap.Console.Tests.PromptTests

let private envOf (pairs: (string * string) list) (name: string) =
    pairs |> List.tryFind (fun (k, _) -> k = name) |> Option.map snd

let private glyphs (pairs: (string * string) list) (windows: bool) = Capability.glyphSet (envOf pairs) windows

let private ascii = GlyphSet.Ascii
let private unicode = GlyphSet.Unicode

// ---- the symbol table -------------------------------------------------------------------------------

[<Theory>]
[<InlineData("Success", "✔", "OK")>]
[<InlineData("Failure", "✘", "x")>]
[<InlineData("Warning", "⚠", "!")>]
[<InlineData("Info", "ℹ", "i")>]
[<InlineData("Tip", "💡", "*")>]
[<InlineData("Bullet", "•", "*")>]
[<InlineData("Arrow", "→", "->")>]
[<InlineData("Ellipsis", "…", "...")>]
[<InlineData("Pointer", "❯", ">")>]
[<InlineData("Prompt", "›", ">")>]
[<InlineData("Mask", "•", "*")>]
[<InlineData("Checked", "◉", "(x)")>]
[<InlineData("Unchecked", "◯", "( )")>]
let ``each symbol in Unicode and ASCII`` (name: string, uni: string, asc: string) =
    let s = (Symbols.tryName name).Value
    Assert.Equal(uni, Symbols.glyph unicode s)
    Assert.Equal(asc, Symbols.glyph ascii s)

[<Fact>]
let ``every symbol is covered by the table above`` () = Assert.Equal(13, Symbols.all.Length)

[<Fact>]
let ``the Unicode symbols that were hard-coded are unchanged`` () =
    Assert.Equal("✔", Symbols.glyph unicode Symbol.Success)
    Assert.Equal("✘", Symbols.glyph unicode Symbol.Failure)
    Assert.Equal("›", Symbols.glyph unicode Symbol.Prompt)
    Assert.Equal("•", Symbols.glyph unicode Symbol.Mask)
    Assert.Equal("❯", Symbols.glyph unicode Symbol.Pointer)

[<Fact>]
let ``the failure, warning, info, bullet, pointer, prompt and mask symbols are one column in both sets`` () =
    for s in [ Symbol.Failure; Symbol.Warning; Symbol.Info; Symbol.Bullet; Symbol.Pointer; Symbol.Prompt; Symbol.Mask ] do
        Assert.Equal(1, Width.display (Symbols.glyph unicode s))
        Assert.Equal(1, Width.display (Symbols.glyph ascii s))

[<Fact>]
let ``the ASCII forms of success, ellipsis, arrow and checkboxes are 2, 3, 2 and 3 columns`` () =
    Assert.Equal(2, Width.display (Symbols.glyph ascii Symbol.Success))
    Assert.Equal(3, Width.display (Symbols.glyph ascii Symbol.Ellipsis))
    Assert.Equal(2, Width.display (Symbols.glyph ascii Symbol.Arrow))
    Assert.Equal(3, Width.display (Symbols.glyph ascii Symbol.Checked))
    Assert.Equal(3, Width.display (Symbols.glyph ascii Symbol.Unchecked))

[<Fact>]
let ``every ASCII form is printable 7-bit ASCII`` () =
    for s in Symbols.all do
        let g = Symbols.glyph ascii s
        Assert.True(g |> Seq.forall (fun c -> int c >= 32 && int c < 127), Symbols.name s)

[<Fact>]
let ``names round trip and are matched ignoring case`` () =
    for s in Symbols.all do
        Assert.Equal(Some s, Symbols.tryName (Symbols.name s))

    Assert.Equal(Some Symbol.Success, Symbols.tryName " SUCCESS ")
    Assert.Equal(None, Symbols.tryName "nope")
    Assert.Equal(None, Symbols.tryName "")

[<Fact>]
let ``emoji exist for the status symbols and the tip only`` () =
    Assert.Equal(Some "✅", Symbols.emoji Symbol.Success)
    Assert.Equal(Some "❌", Symbols.emoji Symbol.Failure)
    Assert.Equal(Some "⚠️", Symbols.emoji Symbol.Warning)
    Assert.Equal(Some "ℹ️", Symbols.emoji Symbol.Info)
    Assert.Equal(Some "💡", Symbols.emoji Symbol.Tip)
    Assert.Equal(None, Symbols.emoji Symbol.Bullet)

[<Fact>]
let ``emojiOr uses the emoji in Unicode and the ASCII form otherwise`` () =
    Assert.Equal("✅", Symbols.emojiOr unicode Symbol.Success)
    Assert.Equal("OK", Symbols.emojiOr ascii Symbol.Success)
    Assert.Equal("•", Symbols.emojiOr unicode Symbol.Bullet)
    Assert.Equal("*", Symbols.emojiOr ascii Symbol.Bullet)

// ---- theme integration ------------------------------------------------------------------------------

[<Fact>]
let ``the status symbols use the theme element of the same name`` () =
    Assert.Equal(Some ThemeElement.Success, Symbols.role Symbol.Success)
    Assert.Equal(Some ThemeElement.Failure, Symbols.role Symbol.Failure)
    Assert.Equal(Some ThemeElement.Warning, Symbols.role Symbol.Warning)
    Assert.Equal(Some ThemeElement.Info, Symbols.role Symbol.Info)
    Assert.Equal(Some ThemeElement.Tip, Symbols.role Symbol.Tip)
    Assert.Equal(None, Symbols.role Symbol.Ellipsis)

[<Fact>]
let ``paint styles a symbol with its theme role`` () =
    Assert.Equal("\u001b[32m✔\u001b[0m", Symbols.paint Colour16 Theme.defaultTheme unicode Symbol.Success)
    Assert.Equal("\u001b[31mx\u001b[0m", Symbols.paint Colour16 Theme.defaultTheme ascii Symbol.Failure)
    Assert.Equal("\u001b[33m⚠\u001b[0m", Symbols.paint Colour16 Theme.defaultTheme unicode Symbol.Warning)
    Assert.Equal("\u001b[36mi\u001b[0m", Symbols.paint Colour16 Theme.defaultTheme ascii Symbol.Info)

[<Fact>]
let ``paint follows the theme and is plain without colour`` () =
    Assert.Equal("✔", Symbols.paint NoColour Theme.winter unicode Symbol.Success)
    Assert.Equal("→", Symbols.paint TrueColour Theme.winter unicode Symbol.Arrow)
    let styled = Symbols.paint TrueColour Theme.winter unicode Symbol.Success
    Assert.Contains("38;2;163;190;140", styled)

[<Fact>]
let ``a custom theme restyles the symbols`` () =
    let pink = Style.empty |> Style.fg (Rgb(255uy, 0uy, 128uy))
    let t = Theme.create "mine" Background.Dark |> Theme.withStyle ThemeElement.Success pink
    Assert.Equal("\u001b[38;2;255;0;128m✔\u001b[0m", Symbols.paint TrueColour t unicode Symbol.Success)

// ---- Unicode detection ------------------------------------------------------------------------------

[<Theory>]
[<InlineData("TERM", "linux")>]
[<InlineData("TERM", "dumb")>]
[<InlineData("LANG", "en_US.ISO-8859-1")>]
[<InlineData("LANG", "en_US.iso88591")>]
[<InlineData("LANG", "C.ASCII")>]
[<InlineData("LANG", "en_US.US-ASCII")>]
[<InlineData("LANG", "ANSI_X3.4-1968")>]
[<InlineData("LC_ALL", "de_DE.ISO-8859-15@euro")>]
[<InlineData("LC_CTYPE", "ja_JP.eucJP")>]
let ``these environments get ASCII`` (name: string, value: string) =
    Assert.Equal(ascii, glyphs [ name, value ] false)

[<Theory>]
[<InlineData("LANG", "en_US.UTF-8")>]
[<InlineData("LANG", "en_US.utf8")>]
[<InlineData("LANG", "C.UTF-8")>]
[<InlineData("LANG", "nl_NL.UTF-8@euro")>]
[<InlineData("LANG", "C")>]
[<InlineData("LANG", "POSIX")>]
[<InlineData("LANG", "en_US")>]
[<InlineData("LANG", "")>]
[<InlineData("TERM", "xterm-256color")>]
[<InlineData("TERM", "xterm-ghostty")>]
let ``these environments get Unicode`` (name: string, value: string) =
    Assert.Equal(unicode, glyphs [ name, value ] false)

[<Fact>]
let ``no environment at all is Unicode, so output stays as it was`` () = Assert.Equal(unicode, glyphs [] false)

[<Fact>]
let ``the locale is read from LC_ALL, then LC_CTYPE, then LANG, skipping empty ones`` () =
    Assert.Equal(unicode, glyphs [ "LC_ALL", "en_US.UTF-8"; "LANG", "C.ASCII" ] false)
    Assert.Equal(ascii, glyphs [ "LC_ALL", "C.ASCII"; "LANG", "en_US.UTF-8" ] false)
    Assert.Equal(ascii, glyphs [ "LC_ALL", ""; "LC_CTYPE", "en_US.ISO-8859-1"; "LANG", "en_US.UTF-8" ] false)
    Assert.Equal(unicode, glyphs [ "LC_ALL", "  "; "LANG", "en_US.UTF-8" ] false)

[<Fact>]
let ``a UTF-8 locale does not rescue the Linux console`` () =
    Assert.Equal(ascii, glyphs [ "TERM", "linux"; "LANG", "en_US.UTF-8" ] false)

[<Theory>]
[<InlineData("WT_SESSION", "x")>]
[<InlineData("TERM_PROGRAM", "vscode")>]
[<InlineData("ConEmuTask", "{cmd}")>]
[<InlineData("TERMINUS_SUBLIME", "1")>]
[<InlineData("TERM", "xterm-256color")>]
[<InlineData("TERM", "alacritty")>]
[<InlineData("TERM", "rxvt-unicode")>]
let ``a modern Windows terminal gets Unicode`` (name: string, value: string) =
    Assert.Equal(unicode, glyphs [ name, value ] true)

[<Fact>]
let ``the legacy Windows console gets ASCII`` () =
    Assert.Equal(ascii, glyphs [] true)
    Assert.Equal(ascii, glyphs [ "LANG", "en_US.UTF-8" ] true)
    Assert.Equal(ascii, glyphs [ "TERM", "dumb"; "WT_SESSION", "x" ] true)

// ---- Terminal ---------------------------------------------------------------------------------------

let private termOf (g: GlyphSet) (level: ColourLevel) (tty: bool) =
    let sb = System.Text.StringBuilder()
    let t = { TestTerminal.make (fun s -> sb.Append s |> ignore) 40 tty level with Glyphs = g }
    t, (fun () -> sb.ToString())

[<Fact>]
let ``Terminal symbol draws in the terminal's glyphs and theme`` () =
    let t, _ = termOf ascii Colour16 true
    Assert.Equal("\u001b[32mOK\u001b[0m", Terminal.symbol t Symbol.Success)
    Assert.Equal("\u001b[32m✔\u001b[0m", Terminal.symbol (Terminal.withGlyphs unicode t) Symbol.Success)

[<Fact>]
let ``Terminal withGlyphs overrides detection both ways`` () =
    let t, _ = termOf unicode NoColour true
    Assert.Equal("OK", Terminal.symbol (Terminal.withGlyphs ascii t) Symbol.Success)
    Assert.Equal("✔", Terminal.symbol (Terminal.withGlyphs unicode (Terminal.withGlyphs ascii t)) Symbol.Success)

[<Fact>]
let ``Terminal withColour overrides detection and keeps SupportsColour in step`` () =
    let t, out = termOf ascii Colour16 true
    let off = Terminal.withColour NoColour t
    Assert.False off.SupportsColour
    Assert.Equal(NoColour, off.ColourLevel)
    Assert.Equal("OK", Terminal.symbol off Symbol.Success)
    Terminal.print off (Style.empty |> Style.bold) "x"
    Assert.Equal("x", out ())
    let on = Terminal.withColour Colour16 off
    Assert.True on.SupportsColour
    Assert.Equal("\u001b[32mOK\u001b[0m", Terminal.symbol on Symbol.Success)

// ---- Width.truncateWith -----------------------------------------------------------------------------

[<Fact>]
let ``truncateWith ends in the given ellipsis and stays within the width`` () =
    Assert.Equal("hel...", Width.truncateWith "..." 6 "hello world")
    Assert.Equal("hello world", Width.truncateWith "..." 11 "hello world")
    Assert.Equal("hello…", Width.truncateWith "…" 6 "hello world")
    Assert.Equal(6, Width.display (Width.truncateWith "..." 6 "hello world"))

[<Fact>]
let ``truncateWith shows only the part of the ellipsis that fits`` () =
    Assert.Equal("..", Width.truncateWith "..." 2 "hello")
    Assert.Equal(".", Width.truncateWith "..." 1 "hello")
    Assert.Equal("", Width.truncateWith "..." 0 "hello")

[<Fact>]
let ``truncateWith keeps escapes and truncate is unchanged`` () =
    Assert.Equal("\u001b[1mhe...\u001b[0m", Width.truncateWith "..." 5 "\u001b[1mhello world\u001b[0m")
    Assert.Equal(Width.truncate 5 "hello world", Width.truncateWith "…" 5 "hello world")

// ---- spinner, progress and lines --------------------------------------------------------------------

[<Fact>]
let ``Spinner forGlyphs keeps Unicode and replaces non-ASCII frames`` () =
    Assert.Equal(Spinner.dots, Spinner.forGlyphs unicode Spinner.dots)
    Assert.Equal(Spinner.line, Spinner.forGlyphs ascii Spinner.dots)
    Assert.Equal(Spinner.line, Spinner.forGlyphs ascii Spinner.moon)

[<Fact>]
let ``Spinner forGlyphs leaves an ASCII spinner and a custom ASCII spinner alone`` () =
    Assert.Equal(Spinner.line, Spinner.forGlyphs ascii Spinner.line)
    let mine = Spinner.ofFrames [ "a"; "b" ]
    Assert.Equal(mine, Spinner.forGlyphs ascii mine)

[<Fact>]
let ``every built-in spinner has ASCII frames after forGlyphs`` () =
    for (_, sp) in Spinner.all do
        let f = Spinner.forGlyphs ascii sp
        Assert.True(f.Frames |> List.forall (fun x -> x |> Seq.forall (fun c -> int c >= 32 && int c < 127)))

[<Fact>]
let ``Progress styleFor swaps block glyphs for ASCII ones`` () =
    Assert.Equal(Progress.blocks, Progress.styleFor unicode Progress.blocks)
    Assert.Equal(Progress.ascii, Progress.styleFor ascii Progress.blocks)
    Assert.Equal(Progress.ascii, Progress.styleFor ascii Progress.ascii)

[<Fact>]
let ``Progress renderFor draws an ASCII bar and equals render for Unicode`` () =
    let b = Progress.bar |> Progress.withLabel "Build"
    Assert.Equal(Progress.render b 0.5 30, Progress.renderFor unicode b 0.5 30)
    Assert.Equal("Build [########---------]  50%", Progress.renderFor ascii b 0.5 30)

[<Fact>]
let ``Progress renderFor shortens a long label with three dots in ASCII`` () =
    let b = Progress.bar |> Progress.withLabel "A very long label indeed"
    let r = Progress.renderFor ascii b 0.5 30
    Assert.Contains("...", r)
    Assert.DoesNotContain("…", r)
    Assert.True(Width.display r <= 30)

let private view (msg: string) : TaskView =
    { Message = msg; Pos = 5L; Len = Some 10L; Unit = Items; ElapsedMs = 1000L; Finished = false; Tick = 0 }

[<Fact>]
let ``Line renderFor with Unicode is render`` () =
    let v = view "task"
    Assert.Equal(Line.render NoColour Line.classic v 40, Line.renderFor unicode NoColour Line.classic v 40)
    Assert.Equal(Line.render NoColour Line.spinner v 40, Line.renderFor unicode NoColour Line.spinner v 40)

[<Fact>]
let ``Line renderFor in ASCII uses a plain spinner, plain bars and three dots`` () =
    let v = view "downloading a rather long file name"
    let spin = Line.renderFor ascii NoColour Line.spinner v 20
    Assert.StartsWith("|", spin)
    Assert.Contains("...", spin)
    Assert.True(spin |> Seq.forall (fun c -> int c < 128))
    let bar = Line.renderFor ascii NoColour Line.classic (view "x") 40
    Assert.True(bar |> Seq.forall (fun c -> int c < 128))
    Assert.Contains("#", bar)

[<Fact>]
let ``Line forGlyphs reaches into styled, fixed and unit columns`` () =
    let cols = [ Styled(Style.empty, Fixed(3, Spin Spinner.dots)); As(Bytes, Bar(Progress.blocks, Some 5)) ]

    match Line.forGlyphs ascii cols with
    | [ Styled(_, Fixed(3, Spin s)); As(Bytes, Bar(b, Some 5)) ] ->
        Assert.Equal(Spinner.line, s)
        Assert.Equal(Progress.ascii, b)
    | other -> failwithf "unexpected %A" other

    Assert.Equal<LineColumn list>(cols, Line.forGlyphs unicode cols)

// ---- Multi ------------------------------------------------------------------------------------------

[<Fact>]
let ``Multi finished lines use the glyphs and never exceed the width`` () =
    Assert.Equal("✔ built", Multi.finishedLineFor unicode Theme.defaultTheme NoColour true "built" 40)
    Assert.Equal("OK built", Multi.finishedLineFor ascii Theme.defaultTheme NoColour true "built" 40)
    Assert.Equal("x broke", Multi.finishedLineFor ascii Theme.defaultTheme NoColour false "broke" 40)
    let cut = Multi.finishedLineFor ascii Theme.defaultTheme NoColour true "a message that is long" 12
    Assert.Equal("OK a mess...", cut)
    Assert.Equal(12, Width.display cut)

[<Fact>]
let ``Multi finishedLineThemed is unchanged`` () =
    Assert.Equal(Multi.finishedLineFor unicode Theme.winter TrueColour true "ok" 40, Multi.finishedLineThemed Theme.winter TrueColour true "ok" 40)
    Assert.Equal("✔ a messa…", Multi.finishedLine NoColour true "a message that is long" 10)

// ---- the driver -------------------------------------------------------------------------------------

type private Manual() =
    member val Callback: unit -> unit = ignore with get, set

    member t.Ticker: Driver.Ticker =
        fun cb ->
            t.Callback <- cb

            { new System.IDisposable with
                member _.Dispose() = () }

let private clear = "\r\u001b[2K"

[<Fact>]
let ``the driver finishes a spinner with the ASCII symbols`` () =
    let term, out = termOf ascii NoColour true
    let h = Driver.startWith (Manual().Ticker) term Spinner.dots "Working"
    Driver.succeed h "Built"
    Assert.Contains(clear + "OK Built\n", out ())
    Assert.False((out ()).Contains "✔")

[<Fact>]
let ``the driver reports a failure with the ASCII cross`` () =
    let term, out = termOf ascii NoColour true
    let h = Driver.startWith (Manual().Ticker) term Spinner.dots "Working"
    Driver.fail h "Broke"
    Assert.Contains(clear + "x Broke\n", out ())

[<Fact>]
let ``the driver draws ASCII spinner frames on an ASCII terminal`` () =
    let term, out = termOf ascii NoColour true
    let m = Manual()
    let h = Driver.startWith m.Ticker term Spinner.dots "Working"
    m.Callback()
    Assert.Contains(clear + "| Working", out ())
    Assert.Contains(clear + "/ Working", out ())
    Assert.False((out ()) |> Seq.exists (fun c -> c >= '⠀' && c <= '⣿'))

[<Fact>]
let ``the driver is unchanged on a Unicode terminal`` () =
    let term, out = termOf unicode NoColour true
    let h = Driver.startWith (Manual().Ticker) term Spinner.dots "Working"
    Driver.succeed h "Built"
    Assert.Contains(clear + "⠋ Working", out ())
    Assert.Contains(clear + "✔ Built\n", out ())

[<Fact>]
let ``the driver shortens a spinner message with three dots in ASCII`` () =
    let term, out = termOf ascii NoColour true
    Driver.startWith (Manual().Ticker) term Spinner.dots "A message that is far too long for forty columns of terminal" |> ignore
    Assert.Contains("...", out ())
    Assert.DoesNotContain("…", out ())

[<Fact>]
let ``a progress bar on an ASCII terminal uses ASCII glyphs`` () =
    let term, out = termOf ascii NoColour true
    let report = Driver.progress term Progress.bar
    report 0.5
    Assert.Contains("#", out ())
    Assert.False((out ()).Contains "█")

[<Fact>]
let ``a progress bar on a Unicode terminal is unchanged`` () =
    let term, out = termOf unicode NoColour true
    let report = Driver.progress term Progress.bar
    report 0.5
    Assert.Contains("█", out ())

// ---- prompts ----------------------------------------------------------------------------------------

let private promptEnv (g: GlyphSet) (keys: Key list) =
    let term, out = fakeTerm true NoColour
    let term = { term with Glyphs = g }
    Ask.env term (TerminalInput.scripted true keys []), out

[<Fact>]
let ``a text prompt on an ASCII terminal uses > and the tick as a root sign`` () =
    let env, out = promptEnv ascii (typed "Devon" @ [ Key.Enter ])
    Assert.Equal(Ok "Devon", Ask.text env (Ask.Text.config "Name"))
    Assert.Contains("? Name > Devon", out ())
    Assert.EndsWith(collapse + "OK Name > Devon\n", out ())
    Assert.False((out ()).Contains "›")

[<Fact>]
let ``a text prompt on a Unicode terminal is unchanged`` () =
    let env, out = promptEnv unicode (typed "Devon" @ [ Key.Enter ])
    Ask.text env (Ask.Text.config "Name") |> ignore
    Assert.EndsWith(collapse + "✔ Name › Devon\n", out ())

[<Fact>]
let ``a cancelled prompt on an ASCII terminal shows the ASCII cross`` () =
    let env, out = promptEnv ascii [ Key.Escape ]
    Assert.True((Ask.text env (Ask.Text.config "Name")).IsError)
    Assert.Contains("x Name - cancelled", out ())

[<Fact>]
let ``a select prompt on an ASCII terminal points with >`` () =
    let env, out = promptEnv ascii [ Key.Down; Key.Enter ]
    Ask.select env (Ask.Select.config "Region" id [ "eu"; "us"; "ap" ]) |> ignore
    Assert.Contains("> us", out ())
    Assert.Contains("  eu", out ())
    Assert.False((out ()).Contains "❯")

[<Fact>]
let ``a select prompt on a Unicode terminal points with an arrow`` () =
    let env, out = promptEnv unicode [ Key.Enter ]
    Ask.select env (Ask.Select.config "Region" id [ "eu"; "us" ]) |> ignore
    Assert.Contains("❯ eu", out ())

[<Fact>]
let ``a multi select on an ASCII terminal uses (x) and ( )`` () =
    let env, out = promptEnv ascii [ Key.Character ' '; Key.Down; Key.Enter ]
    Ask.multiSelect env (Ask.MultiSelect.config "Features" id [ "auth"; "cache" ]) |> ignore
    Assert.Contains("(x) auth", out ())
    Assert.Contains("( ) cache", out ())
    Assert.False((out ()).Contains "◉")
    Assert.False((out ()).Contains "◯")

[<Fact>]
let ``a password on an ASCII terminal is masked with stars`` () =
    let env, out = promptEnv ascii (typed "abc" @ [ Key.Enter ])
    Ask.password env (Ask.Password.config "Token") |> ignore
    Assert.Contains("? Token > ***", out ())
    Assert.False((out ()).Contains "•")

[<Fact>]
let ``a mask chosen by the app is kept on an ASCII terminal`` () =
    let env, out = promptEnv ascii (typed "abc" @ [ Key.Enter ])
    Ask.password env (Ask.Password.config "Token" |> Ask.Password.withMask '#') |> ignore
    Assert.Contains("? Token > ###", out ())

[<Fact>]
let ``a long answer is shortened with three dots on an ASCII terminal`` () =
    let env, out = promptEnv ascii (typed (System.String('x', 60)) @ [ Key.Enter ])
    Ask.text env (Ask.Text.config "Name") |> ignore
    let last = (out ()).Substring((out ()).LastIndexOf collapse)
    Assert.Contains("...", last)
    Assert.DoesNotContain("…", last)

// ---- renderers --------------------------------------------------------------------------------------

[<Fact>]
let ``Tree forGlyphs draws ASCII guides and Unicode is unchanged`` () =
    let t = Tree.node "root" [ Tree.leaf "a"; Tree.node "b" [ Tree.leaf "c" ] ]
    let uni = Tree.renderWith TreeOptions.defaults t 40
    Assert.Equal(uni, Tree.renderWith (TreeOptions.forGlyphs unicode TreeOptions.defaults) t 40)
    let asc = Tree.renderWith (TreeOptions.forGlyphs ascii TreeOptions.defaults) t 40
    Assert.Equal(Tree.renderWith (TreeOptions.ascii TreeOptions.defaults) t 40, asc)
    Assert.True(asc |> Seq.forall (fun c -> c = '\n' || (int c >= 32 && int c < 127)))
    Assert.Contains("|-- a", asc)
    Assert.Contains("\\-- b", asc)

[<Fact>]
let ``Bullets forGlyphs draws ASCII bullets and Unicode is unchanged`` () =
    let items = [ Bullets.item "one" [ Bullets.leaf "two" ] ]
    let uni = Bullets.renderWith BulletOptions.defaults items 40
    Assert.Equal(uni, Bullets.renderWith (BulletOptions.forGlyphs unicode BulletOptions.defaults) items 40)
    Assert.Contains("•", uni)
    let asc = Bullets.renderWith (BulletOptions.forGlyphs ascii BulletOptions.defaults) items 40
    Assert.True(asc |> Seq.forall (fun c -> c = '\n' || (int c >= 32 && int c < 127)))
    Assert.Contains("- one", asc)

[<Fact>]
let ``Panel forGlyphs draws an ASCII frame and Unicode is unchanged`` () =
    let p = Panel.create "hello" |> Panel.title "T"
    let uni = Panel.render p 20
    Assert.Equal(uni, Panel.render (Panel.forGlyphs unicode p) 20)
    Assert.Contains("┌", uni)
    let asc = Panel.render (Panel.forGlyphs ascii p) 20
    Assert.True(asc |> Seq.forall (fun c -> c = '\n' || (int c >= 32 && int c < 127)))
    Assert.Contains("+", asc)

[<Fact>]
let ``Divider forGlyphs draws a dash line and Unicode is unchanged`` () =
    let d = Divider.titled "Section"
    let uni = Divider.render d 20
    Assert.Equal(uni, Divider.render (Divider.forGlyphs unicode d) 20)
    Assert.Contains("─", uni)
    let asc = Divider.render (Divider.forGlyphs ascii d) 20
    Assert.Equal("- Section -----", asc.Substring(0, 15))
    Assert.True(asc |> Seq.forall (fun c -> int c >= 32 && int c < 127))

let private people =
    Table.empty |> Table.column "Name" |> Table.column "Role" |> Table.row [ "Ada Lovelace"; "Analyst of engines" ] |> Table.row [ "Bob"; "Dev" ]

[<Fact>]
let ``Table forGlyphs draws an ASCII border and Unicode is unchanged`` () =
    let uni = Table.render people 80
    Assert.Equal(uni, Table.render (Table.forGlyphs unicode people) 80)
    Assert.Contains("┌", uni)
    let asc = Table.render (Table.forGlyphs ascii people) 80
    Assert.True(asc |> Seq.forall (fun c -> c = '\n' || (int c >= 32 && int c < 127)))
    Assert.Contains("+------", asc)
    Assert.Contains("| Ada Lovelace", asc)

[<Fact>]
let ``Table forGlyphs cuts cells with three dots in ASCII and an ellipsis in Unicode`` () =
    let narrow = Table.render (Table.forGlyphs ascii people) 24
    Assert.Contains("...", narrow)
    Assert.DoesNotContain("…", narrow)

    for l in narrow.Split('\n') do
        Assert.True(Width.display l <= 24)

    let uni = Table.render people 24
    Assert.Contains("…", uni)

[<Fact>]
let ``Table forGlyphs also covers wrapped columns`` () =
    let t =
        Table.empty
        |> Table.column "Note"
        |> Table.wrapCol 0
        |> Table.row [ "a long sentence that wraps" ]

    let asc = Table.render (Table.forGlyphs ascii t) 14
    Assert.True(asc |> Seq.forall (fun c -> c = '\n' || (int c >= 32 && int c < 127)))

// ---- strict 7-bit -----------------------------------------------------------------------------------

let private isSevenBit (s: string) = s |> Seq.forall (fun c -> int c < 128)

[<Fact>]
let ``everything a driver spinner writes on an ASCII terminal is 7-bit`` () =
    let term, out = termOf ascii Colour16 true
    let m = Manual()
    let h = Driver.startWith m.Ticker term Spinner.moon "Working on something quite long indeed, long enough to be cut off"
    m.Callback()
    Driver.succeed h "Built"
    let h2 = Driver.startWith (Manual().Ticker) term Spinner.dots "Again"
    Driver.fail h2 "Broke"
    Assert.True(isSevenBit (out ()), out ())

[<Fact>]
let ``everything the prompts write on an ASCII terminal is 7-bit`` () =
    let run (keys: Key list) (f: PromptEnv -> unit) =
        let env, out = promptEnv ascii keys
        f env
        Assert.True(isSevenBit (out ()), out ())

    run (typed "Devon" @ [ Key.Enter ]) (fun e -> Ask.text e (Ask.Text.config "Name") |> ignore)
    run [ Key.Escape ] (fun e -> Ask.text e (Ask.Text.config "Name") |> ignore)
    run [ Key.Down; Key.Enter ] (fun e -> Ask.select e (Ask.Select.config "Region" id [ "eu"; "us" ]) |> ignore)
    run [ Key.Character ' '; Key.Enter ] (fun e -> Ask.multiSelect e (Ask.MultiSelect.config "F" id [ "a"; "b" ]) |> ignore)
    run (typed "abc" @ [ Key.Enter ]) (fun e -> Ask.password e (Ask.Password.config "Token") |> ignore)
    run [ Key.Enter ] (fun e -> Ask.confirm e (Ask.Confirm.config "Sure" true) |> ignore)
    run [ Key.Right; Key.Enter ] (fun e -> Ask.toggle e (Ask.Toggle.config "Sure" true) |> ignore)

[<Fact>]
let ``a cancelled prompt on a Unicode terminal keeps its middle dot`` () =
    let env, out = promptEnv unicode [ Key.Escape ]
    Ask.text env (Ask.Text.config "Name") |> ignore
    Assert.Contains("✘ Name · cancelled", out ())

[<Fact>]
let ``group lines, progress lines and finished lines are 7-bit with ASCII glyphs`` () =
    let v = { Message = "a long task name that will need to be cut"; Pos = 5L; Len = Some 10L; Unit = Items; ElapsedMs = 1000L; Finished = false; Tick = 3 }

    for cols in [ Line.classic; Line.spinner; Line.tracked; Line.counter ] do
        Assert.True(isSevenBit (Line.renderFor ascii NoColour cols v 24))

    let tasks =
        [ { Columns = Line.spinner; View = v; Outcome = None }
          { Columns = Line.classic; View = v; Outcome = Some(true, "finished with a long message") } ]

    for l in Multi.renderFor ascii Theme.defaultTheme NoColour tasks 20 do
        Assert.True(isSevenBit l, l)
        Assert.True(Width.display l <= 20)

[<Fact>]
let ``a table, panel, tree, list and divider are 7-bit with ASCII glyphs`` () =
    let t = Table.empty |> Table.column "Name" |> Table.row [ "a long cell that is cut off" ]
    Assert.True(isSevenBit (Table.render (Table.forGlyphs ascii t) 14))
    Assert.True(isSevenBit (Panel.render (Panel.create "x" |> Panel.title "T" |> Panel.forGlyphs ascii) 20))
    Assert.True(isSevenBit (Tree.renderWith (TreeOptions.defaults |> TreeOptions.marks true |> TreeOptions.forGlyphs ascii) (Tree.node "r" [ Tree.leaf "a" ]) 20))
    Assert.True(isSevenBit (Bullets.renderWith (BulletOptions.defaults |> BulletOptions.forGlyphs ascii) [ Bullets.item "a" [ Bullets.leaf "b" ] ] 20))
    Assert.True(isSevenBit (Divider.render (Divider.titled "T" |> Divider.forGlyphs ascii) 20))

// ---- icons in progress-line templates ---------------------------------------------------------------

let private jobView = { Message = "job"; Pos = 1L; Len = Some 2L; Unit = Items; ElapsedMs = 0L; Finished = false; Tick = 0 }

[<Fact>]
let ``a template icon is an Icon column`` () =
    match Line.ofTemplate "[icon=success] {msg}" with
    | Ok [ Icon Symbol.Success; Text " "; Message ] -> ()
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``a styled template icon keeps its style`` () =
    match Line.ofTemplate "[green][icon=failure][/] {msg}" with
    | Ok(Styled(st, Icon Symbol.Failure) :: _) -> Assert.Equal(Some Green, st.Fg)
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``an unknown icon in a template is a template error`` () =
    match Line.ofTemplate "[icon=nope] {msg}" with
    | Error(BadMarkup _) -> ()
    | other -> failwithf "unexpected %A" other

[<Fact>]
let ``a template icon is drawn in the glyph set`` () =
    let cols = Line.template "[icon=success] {msg} [icon=arrow] {pos}/{len}"
    Assert.Equal("✔ job → 1/2", Line.render NoColour cols jobView 40)
    Assert.Equal("✔ job → 1/2", Line.renderFor unicode NoColour cols jobView 40)
    Assert.Equal("OK job -> 1/2", Line.renderFor ascii NoColour cols jobView 40)

[<Fact>]
let ``a template icon is styled by the template's tags`` () =
    let cols = Line.template "[red][icon=failure][/] {msg}"
    Assert.Equal("\u001b[31mx\u001b[0m job", Line.renderFor ascii Colour16 cols jobView 40)
    Assert.Equal("\u001b[31m✘\u001b[0m job", Line.renderFor unicode Colour16 cols jobView 40)

[<Fact>]
let ``a fixed width icon column pads the glyph that is drawn`` () =
    let cols = [ Fixed(4, Icon Symbol.Success); Message ]
    Assert.Equal("   ✔job", Line.renderFor unicode NoColour cols jobView 40)
    Assert.Equal("  OKjob", Line.renderFor ascii NoColour cols jobView 40)

[<Fact>]
let ``every symbol works as a column`` () =
    for s in Symbols.all do
        let cols = [ Icon s ]
        Assert.Equal(Symbols.glyph unicode s, Line.render NoColour cols jobView 40)
        Assert.Equal(Symbols.glyph ascii s, Line.renderFor ascii NoColour cols jobView 40)

[<Fact>]
let ``Line forGlyphs leaves icon columns for renderFor to draw`` () =
    Assert.Equal<LineColumn list>([ Icon Symbol.Info ], Line.forGlyphs ascii [ Icon Symbol.Info ])

[<Fact>]
let ``a template written as a string follows the glyph set for its spinner, bar and message`` () =
    let cols = Line.template "{spinner:moon} {msg} {bar} {pos}/{len}"
    let long = { jobView with Message = "a rather long task name that needs shortening" }
    Assert.Equal(Line.render NoColour cols long 40, Line.renderFor unicode NoColour cols long 40)
    let asc = Line.renderFor ascii NoColour cols long 40
    Assert.True(isSevenBit asc, asc)
    Assert.Contains("...", asc)

[<Fact>]
let ``a template with icons is 7-bit on an ASCII terminal in group lines`` () =
    let tasks =
        [ { Columns = Line.template "[icon=info] {msg} {bar}"; View = jobView; Outcome = None }
          { Columns = Line.template "[icon=success] {msg}"; View = jobView; Outcome = Some(true, "done") } ]

    let lines = Multi.renderFor ascii Theme.defaultTheme NoColour tasks 30
    for l in lines do
        Assert.True(isSevenBit l, l)

    Assert.StartsWith("i job", lines.[0])
    Assert.Equal("OK done", lines.[1])

[<Fact>]
let ``Multi renderFor with Unicode draws the template icon as before`` () =
    let tasks = [ { Columns = Line.template "[icon=info] {msg}"; View = jobView; Outcome = None } ]
    Assert.Equal<string list>([ "ℹ job" ], Multi.renderFor unicode Theme.defaultTheme NoColour tasks 30)
