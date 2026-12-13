/// `MenuBar`: keys and mouse against the state, the bar and its dropdown as snapshots, and a program with a menu
/// bar over a body run with `Scripted.run`, choosing by key and by clicking on what is drawn.
module Flap.Tui.Tests.MenuBarTests

open Xunit
open Flap.Console
open Flap.Tui
open Flap.Tui.Testing
open Flap.Tui.Tests.ProgramHelpers

type private Act =
    | Open
    | Save
    | Quit
    | Copy
    | Paste
    | About

let private menus =
    [ MenuBar.menu "File" [ MenuBar.itemWithHint "Open" "Ctrl+O" Open; MenuBar.item "Save" Save; MenuBar.separator; MenuBar.itemWithHint "Quit" "q" Quit ]
      MenuBar.menu "Edit" [ MenuBar.item "Copy" Copy; MenuBar.item "Paste" Paste ]
      MenuBar.menu "Help" [ MenuBar.item "About" About ] ]

let private key (code: KeyCode) = KeyPress.plain code
let private alt (c: string) = KeyPress.withAlt (KeyPress.ofChar c)
let private plain = Ask.defaultLook ColourLevel.NoColour
let private ascii = { plain with Glyphs = GlyphSet.Ascii }
let private colour = Ask.defaultLook ColourLevel.Colour16

let private feed (state: MenuBar) (presses: KeyPress list) =
    presses
    |> List.fold
        (fun (s, outcomes) p ->
            let u = MenuBar.update menus p s
            u.State, outcomes @ [ u.Outcome ])
        (state, [])

// ---- keys -------------------------------------------------------------------------------------------------------

[<Fact>]
let ``closed, only F10 and Alt with a title's letter open it; everything else is the parent's`` () =
    for p in [ key KeyCode.Down; key KeyCode.Enter; key KeyCode.Escape; KeyPress.ofChar "f"; alt "x"; key (KeyCode.F 9) ] do
        let u = MenuBar.update menus p MenuBar.empty
        Assert.Equal(KeyOutcome.Ignored, u.Outcome)
        Assert.False(MenuBar.isOpen u.State)

    let u = MenuBar.update menus (key (KeyCode.F 10)) MenuBar.empty
    Assert.Equal(KeyOutcome.Moved, u.Outcome)
    Assert.True(MenuBar.isOpen u.State)
    Assert.Equal(0, u.State.Selected)
    // Alt+E opens Edit, whatever the case of the letter
    Assert.Equal(1, (MenuBar.update menus (alt "e") MenuBar.empty).State.Selected)
    Assert.Equal(2, (MenuBar.update menus (alt "H") MenuBar.empty).State.Selected)

[<Fact>]
let ``open, the arrows move over menus and items, skipping separators and wrapping round`` () =
    let s, outcomes = feed MenuBar.empty [ key (KeyCode.F 10); key KeyCode.Down; key KeyCode.Down ]
    Assert.True(outcomes |> List.forall ((=) KeyOutcome.Moved))
    // Open, Save, (separator), Quit: two downs from Open is Quit
    Assert.Equal(Some Quit, MenuBar.current menus s)
    Assert.Equal(Some Open, MenuBar.current menus (fst (feed s [ key KeyCode.Down ])))
    Assert.Equal(Some Quit, MenuBar.current menus (fst (feed s [ key KeyCode.Down; key KeyCode.Up ])))
    Assert.Equal(Some Open, MenuBar.current menus (fst (feed s [ key KeyCode.Home ])))
    Assert.Equal(Some Quit, MenuBar.current menus (fst (feed s [ key KeyCode.Home; key KeyCode.End ])))
    // Right goes to Edit with its first item highlighted, Left from File wraps to Help
    Assert.Equal(Some Copy, MenuBar.current menus (fst (feed s [ key KeyCode.Right ])))
    Assert.Equal(Some About, MenuBar.current menus (fst (feed s [ key KeyCode.Left ])))
    // a letter goes to the next item starting with it
    Assert.Equal(Some Save, MenuBar.current menus (fst (feed s [ KeyPress.ofChar "s" ])))
    // Alt with a letter switches menu while open
    Assert.Equal(Some About, MenuBar.current menus (fst (feed s [ alt "h" ])))

[<Fact>]
let ``Enter chooses and closes, Escape and F10 close; Tab and Ctrl+C stay the parent's`` () =
    let s, _ = feed MenuBar.empty [ key (KeyCode.F 10); key KeyCode.Right; key KeyCode.Down ]
    let chosen = MenuBar.update menus (key KeyCode.Enter) s
    Assert.Equal(KeyOutcome.Submitted, chosen.Outcome)
    Assert.False(MenuBar.isOpen chosen.State)
    Assert.Equal(Some Paste, MenuBar.current menus chosen.State)

    for p in [ key KeyCode.Escape; key (KeyCode.F 10) ] do
        let u = MenuBar.update menus p s
        Assert.Equal(KeyOutcome.Cancelled, u.Outcome)
        Assert.False(MenuBar.isOpen u.State)

    Assert.Equal(KeyOutcome.Ignored, (MenuBar.update menus (key KeyCode.Tab) s).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (MenuBar.update menus (KeyPress.withCtrl (KeyPress.ofChar "c")) s).Outcome)
    // F10 after a choice opens the menu used last
    Assert.Equal(1, (MenuBar.update menus (key (KeyCode.F 10)) chosen.State).State.Selected)

[<Fact>]
let ``no menus: every key is ignored and nothing throws`` () =
    let none: Menu<Act> list = []

    for p in [ key (KeyCode.F 10); alt "f"; key KeyCode.Down; key KeyCode.Enter ] do
        Assert.Equal(KeyOutcome.Ignored, (MenuBar.update none p MenuBar.empty).Outcome)

    Assert.Equal(None, MenuBar.current none MenuBar.empty)
    Assert.Equal(None, MenuBar.dropdown plain 30 none (MenuBar.openAt none 0 MenuBar.empty))

// ---- view -------------------------------------------------------------------------------------------------------

let private screen (look: Look) (width: int) (height: int) (state: MenuBar) : string =
    let size = size width height
    let body = List.replicate (height - 1) (String.replicate width ".")
    let lines = (MenuBar.view look width menus state).Lines @ body
    MenuBar.overlay look size 0 menus state lines |> List.map (fun l -> "|" + l + "|") |> String.concat "\n"

[<Fact>]
let ``view snapshots`` () =
    let opened i = MenuBar.openAt menus i MenuBar.empty
    let onQuit = fst (feed (opened 0) [ key KeyCode.End ])

    let text =
        [ "closed\n" + screen plain 30 4 MenuBar.empty
          "File open\n" + screen plain 30 7 (opened 0)
          "File open, on Quit\n" + screen plain 30 7 onQuit
          "Edit open\n" + screen plain 30 5 (opened 1)
          "Help open near the right edge: moved left to fit\n" + screen plain 16 4 (opened 2)
          "ascii\n" + screen ascii 30 7 (opened 0)
          "narrow bar\n" + screen plain 8 2 MenuBar.empty
          "colour\n" + (screen colour 30 7 onQuit).Replace("\u001b", "\\e") ]
        |> String.concat "\n\n"

    verify "tui/menubar-view.txt" (text + "\n")

[<Fact>]
let ``the bar is always exactly the width`` () =
    for w in 1..40 do
        for s in [ MenuBar.empty; MenuBar.openAt menus 1 MenuBar.empty ] do
            Assert.Equal(w, Width.display (MenuBar.view plain w menus s).Lines.Head)

// ---- mouse ------------------------------------------------------------------------------------------------------

let private clickAt (column: int) (row: int) = MouseEvent.press MouseButton.Left column row

let private frameOf (state: MenuBar) =
    let lines = (MenuBar.view plain 30 menus state).Lines @ List.replicate 6 ""
    Frame.ofLines (MenuBar.overlay plain (size 30 7) 0 menus state lines)

let private clickText (needle: string) (state: MenuBar) =
    match find needle (frameOf state) with
    | Some(c, r) -> MenuBar.updateMouse plain 30 menus (clickAt c r) state
    | None -> failwith needle

[<Fact>]
let ``a click on a title opens its menu, and again closes it`` () =
    let u = clickText "Edit" MenuBar.empty
    Assert.Equal(KeyOutcome.Moved, u.Outcome)
    Assert.Equal(1, u.State.Selected)
    Assert.True(MenuBar.isOpen u.State)
    let again = clickText "Edit" u.State
    Assert.Equal(KeyOutcome.Cancelled, again.Outcome)
    Assert.False(MenuBar.isOpen again.State)
    // another title switches menu
    Assert.Equal(2, (clickText "Help" u.State).State.Selected)

[<Fact>]
let ``a click on an item chooses it; on a separator or the border it is kept; outside it closes`` () =
    let opened = MenuBar.openAt menus 0 MenuBar.empty
    let u = clickText "Quit" opened
    Assert.Equal(KeyOutcome.Submitted, u.Outcome)
    Assert.False(MenuBar.isOpen u.State)
    Assert.Equal(Some Quit, MenuBar.current menus u.State)

    // the separator is the fourth line of the box (top border, Open, Save, rule): bar row 0, box rows 1..6
    let rule = MenuBar.updateMouse plain 30 menus (clickAt 3 4) opened
    Assert.Equal(KeyOutcome.Moved, rule.Outcome)
    Assert.True(MenuBar.isOpen rule.State)
    let border = MenuBar.updateMouse plain 30 menus (clickAt 3 1) opened
    Assert.Equal(KeyOutcome.Moved, border.Outcome)

    let outside = MenuBar.updateMouse plain 30 menus (clickAt 28 5) opened
    Assert.Equal(KeyOutcome.Cancelled, outside.Outcome)
    Assert.False(MenuBar.isOpen outside.State)
    // the bar past the last title closes an open menu, and is ignored when closed
    Assert.Equal(KeyOutcome.Cancelled, (MenuBar.updateMouse plain 30 menus (clickAt 28 0) opened).Outcome)
    Assert.Equal(KeyOutcome.Ignored, (MenuBar.updateMouse plain 30 menus (clickAt 28 0) MenuBar.empty).Outcome)

[<Fact>]
let ``a dropdown moved left to fit is clicked where it is drawn`` () =
    let opened = MenuBar.openAt menus 2 MenuBar.empty
    let lines = (MenuBar.view plain 16 menus opened).Lines @ List.replicate 3 ""
    let frame = Frame.ofLines (MenuBar.overlay plain (size 16 4) 0 menus opened lines)
    let c, r = (find "About" frame).Value
    let u = MenuBar.updateMouse plain 16 menus (clickAt c r) opened
    Assert.Equal(KeyOutcome.Submitted, u.Outcome)
    Assert.Equal(Some About, MenuBar.current menus u.State)

[<Fact>]
let ``while open every other event is the menu's; while closed it is the parent's`` () =
    let opened = MenuBar.openAt menus 0 MenuBar.empty

    for m in [ MouseEvent.wheel MouseAction.WheelDown 3 3; MouseEvent.release MouseButton.Left 3 3; MouseEvent.press MouseButton.Right 3 3; { clickAt 3 3 with Ctrl = true } ] do
        Assert.Equal(KeyOutcome.Moved, (MenuBar.updateMouse plain 30 menus m opened).Outcome)
        Assert.Equal(KeyOutcome.Ignored, (MenuBar.updateMouse plain 30 menus m MenuBar.empty).Outcome)

    // closed, a click under the bar is not the menu's
    Assert.Equal(KeyOutcome.Ignored, (MenuBar.updateMouse plain 30 menus (clickAt 3 3) MenuBar.empty).Outcome)

// ---- in a program -----------------------------------------------------------------------------------------------

type private Model = { Bar: MenuBar; Log: string list; Size: Size }

let private name (a: Act) =
    match a with
    | Open -> "open"
    | Save -> "save"
    | Quit -> "quit"
    | Copy -> "copy"
    | Paste -> "paste"
    | About -> "about"

let private program: Program<Model, unit> =
    let choose (u: Updated<MenuBar>) (m: Model) =
        match u.Outcome with
        | KeyOutcome.Submitted ->
            match MenuBar.current menus u.State with
            | Some Quit -> { m with Bar = u.State }, Cmd.Quit
            | Some a -> { m with Bar = u.State; Log = m.Log @ [ name a ] }, Cmd.none
            | None -> { m with Bar = u.State }, Cmd.none
        | _ -> { m with Bar = u.State }, Cmd.none

    Program.ofEvents
        (fun size -> { Bar = MenuBar.empty; Log = []; Size = size }, Cmd.none)
        (fun e m ->
            match e with
            | Event.Key k -> choose (MenuBar.update menus k m.Bar) m
            | Event.Mouse mouse -> choose (MenuBar.updateMouse plain m.Size.Width menus mouse m.Bar) m
            | Event.Resize s -> { m with Size = s }, Cmd.none
            | _ -> m, Cmd.none)
        (fun size m ->
            let body = [ for i in 1 .. size.Height - 2 -> if i <= m.Log.Length then "did " + m.Log.[i - 1] else "" ]
            let status = StatusLine.view plain ThemeElement.Info size.Width "" (MenuBar.hints plain m.Bar)
            let lines = (MenuBar.view plain size.Width menus m.Bar).Lines @ body @ [ status ]
            Frame.ofLines (MenuBar.overlay plain size 0 menus m.Bar lines))

[<Fact>]
let ``a menu bar over a body: open with a key, choose with the arrows, then with clicks on what is drawn`` () =
    let start = Scripted.run { ScreenSize = size 50 8; Mode = Mode.AlternateScreen } program []
    let first = List.last start.Frames
    let cues = [ send (Input.Event(Event.Key(alt "e"))); send (press KeyCode.Down); send (press KeyCode.Enter); send (clickOn "File" first) ]
    let r = Scripted.run { ScreenSize = size 50 8; Mode = Mode.AlternateScreen } program cues
    let opened = List.last r.Frames
    let r = Scripted.run { ScreenSize = size 50 8; Mode = Mode.AlternateScreen } program (cues @ [ send (clickOn "Save" opened) ])
    let afterSave = List.last r.Frames
    let r = Scripted.run { ScreenSize = size 50 8; Mode = Mode.AlternateScreen } program (cues @ [ send (clickOn "Save" opened); send (clickOn "File" afterSave) ])
    let reopened = List.last r.Frames
    let all = cues @ [ send (clickOn "Save" opened); send (clickOn "File" afterSave); send (clickOn "Quit" reopened) ]
    let r = Scripted.run { ScreenSize = size 50 8; Mode = Mode.AlternateScreen } program all

    verify "tui/menubar-program-frames.txt" (framesText r.Frames)
    Assert.True r.Quit
    Assert.Equal<string list>([ "paste"; "save" ], r.Model.Log)
    // the hints follow the bar: F10 while closed, the menu keys while open
    Assert.Contains("F10 menu", text first)
    Assert.Contains("Esc close", text opened)
