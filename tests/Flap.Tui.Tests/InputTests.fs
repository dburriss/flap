module Flap.Tui.Tests.InputTests

open Xunit
open Flap.Tui
open Flap.Tui.Tests.TestHelpers

let private readAll (steps: ScriptStep list) : string =
    let next = EventReader.create EventReader.defaultEscapeTimeoutMs (InputSource.scripted steps)
    let events = ResizeArray<Event>()
    let mutable go = true

    while go do
        match next () with
        | Some e -> events.Add e
        | None -> go <- false

    showAll (List.ofSeq events)

[<Fact>]
let ``several keys in one read are several events`` () =
    Assert.Equal("j j j", readAll [ ScriptStep.Bytes(bytes "jjj") ])

[<Fact>]
let ``a pause after ESC makes it Escape`` () =
    Assert.Equal("Escape j", readAll [ ScriptStep.Bytes(raw [ 0x1B ]); ScriptStep.Pause; ScriptStep.Bytes(bytes "j") ])

[<Fact>]
let ``ESC then a key with no pause is Alt with the key`` () =
    Assert.Equal("Alt+j", readAll [ ScriptStep.Bytes(raw [ 0x1B ]); ScriptStep.Bytes(bytes "j") ])

[<Fact>]
let ``a sequence split across reads is one key`` () =
    Assert.Equal("Up", readAll [ ScriptStep.Bytes(raw [ 0x1B ]); ScriptStep.Bytes(bytes "[A") ])

[<Fact>]
let ``a final ESC is delivered at the end of the input`` () =
    Assert.Equal("a Escape", readAll [ ScriptStep.Bytes(bytes "a\u001b") ])

[<Fact>]
let ``a pause with nothing buffered is skipped`` () =
    Assert.Equal("a", readAll [ ScriptStep.Pause; ScriptStep.Bytes(bytes "a"); ScriptStep.Pause ])

[<Fact>]
let ``an empty script has no events`` () =
    Assert.Equal("", readAll [])

[<Fact>]
let ``the reader waits for ever when nothing is buffered, and for the escape timeout after an ESC`` () =
    let timeouts = ResizeArray<int>()
    let inner = InputSource.scripted [ ScriptStep.Bytes(raw [ 0x1B ]); ScriptStep.Pause ]

    let source =
        { Read =
            fun t ->
                timeouts.Add t
                inner.Read t }

    let next = EventReader.create 42 source
    Assert.Equal(Some(Event.Key(KeyPress.plain KeyCode.Escape)), next ())
    Assert.Equal<int list>([ -1; 42 ], List.ofSeq timeouts)

[<Fact>]
let ``after the end of the input the reader keeps returning None`` () =
    let next = EventReader.create 50 (InputSource.scripted [ ScriptStep.Bytes(bytes "a") ])
    Assert.Equal(Some(Event.Key(KeyPress.ofChar "a")), next ())
    Assert.Equal(None, next ())
    Assert.Equal(None, next ())

[<Fact>]
let ``a paste split across reads arrives as one event`` () =
    Assert.Equal(
        "paste[hi there] x",
        readAll
            [ ScriptStep.Bytes(bytes "\u001b[200~hi")
              ScriptStep.Pause
              ScriptStep.Bytes(bytes " there\u001b[201~x") ]
    )
