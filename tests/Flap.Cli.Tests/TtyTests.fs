/// Keys from the controlling terminal (`Tty`): the bytes a terminal in raw mode sends, decoded into the
/// `Flap.Console.Key`s the prompts read, and raw mode held only while a key is awaited. The real `/dev/tty` is
/// not opened here; these feed bytes from a scripted source.
module Flap.Cli.Tests.TtyTests

open System
open Xunit
open Flap.Console
open Flap.Tui
open Flap.Cli

let private bytes (text: string) : ScriptStep = ScriptStep.Bytes(Text.Encoding.UTF8.GetBytes text)

/// No raw mode: the terminal side is not under test.
let private noRaw () : unit -> unit = ignore

/// Every key the steps decode to.
let private keysOf (steps: ScriptStep list) : Key list =
    let read = Tty.readKey noRaw (InputSource.scripted steps)
    let rec go acc =
        match read () with
        | Some k -> go (k :: acc)
        | None -> List.rev acc
    go []

[<Fact>]
let ``printable characters are keys`` () =
    Assert.Equal<Key list>([ Key.Character 'a'; Key.Character 'B'; Key.Character ' ' ], keysOf [ bytes "aB " ])

[<Fact>]
let ``a UTF-8 character split across reads is one key`` () =
    let e = Text.Encoding.UTF8.GetBytes "é"
    Assert.Equal<Key list>(
        [ Key.Character 'é' ],
        keysOf [ ScriptStep.Bytes [| e.[0] |]; ScriptStep.Bytes [| e.[1] |] ]
    )

[<Fact>]
let ``arrow keys`` () =
    Assert.Equal<Key list>(
        [ Key.Up; Key.Down; Key.Right; Key.Left ],
        keysOf [ bytes "\u001b[A\u001b[B\u001b[C\u001b[D" ]
    )

[<Fact>]
let ``arrow keys in application mode`` () =
    Assert.Equal<Key list>([ Key.Up; Key.Down ], keysOf [ bytes "\u001bOA\u001bOB" ])

[<Fact>]
let ``enter, tab, backspace and delete`` () =
    Assert.Equal<Key list>(
        [ Key.Enter; Key.Tab; Key.Backspace; Key.Backspace; Key.Delete ],
        keysOf [ bytes "\r\t\u007f\b\u001b[3~" ]
    )

[<Fact>]
let ``home, end, page up and page down`` () =
    Assert.Equal<Key list>(
        [ Key.Home; Key.End; Key.PageUp; Key.PageDown ],
        keysOf [ bytes "\u001b[H\u001b[F\u001b[5~\u001b[6~" ]
    )

[<Fact>]
let ``ctrl+c is a key, not a signal`` () =
    Assert.Equal<Key list>([ Key.Ctrl 'c' ], keysOf [ bytes "\u0003" ])

[<Fact>]
let ``a lone escape is a key once the timeout passes`` () =
    Assert.Equal<Key list>([ Key.Escape; Key.Character 'x' ], keysOf [ bytes "\u001b"; ScriptStep.Pause; bytes "x" ])

[<Fact>]
let ``an escape at the end of the input is a key`` () =
    Assert.Equal<Key list>([ Key.Escape ], keysOf [ bytes "\u001b" ])

[<Fact>]
let ``keys that Key cannot say are skipped`` () =
    // F1, Alt+x, Ctrl+Right, then a
    Assert.Equal<Key list>([ Key.Character 'a' ], keysOf [ bytes "\u001bOP\u001bx\u001b[1;5Ca" ])

[<Fact>]
let ``a bracketed paste types its printable characters`` () =
    Assert.Equal<Key list>(
        [ Key.Character 'h'; Key.Character 'i'; Key.Character '!' ],
        keysOf [ bytes "\u001b[200~hi\n!\u001b[201~" ]
    )

[<Fact>]
let ``several keys in one read come out one per call`` () =
    let read = Tty.readKey noRaw (InputSource.scripted [ bytes "ab" ])
    Assert.Equal(Some(Key.Character 'a'), read ())
    Assert.Equal(Some(Key.Character 'b'), read ())
    Assert.Equal(None, read ())

// ---- raw mode --------------------------------------------------------------------------------------------

[<Fact>]
let ``raw mode is held while a key is read and put back after`` () =
    let log = Collections.Generic.List<string>()
    let raw () =
        log.Add "enter"
        fun () -> log.Add "restore"
    let source =
        { Read =
            fun _ ->
                log.Add "read"
                ReadResult.Data [| byte 'a' |] }
    let read = Tty.readKey raw source
    Assert.Equal(Some(Key.Character 'a'), read ())
    Assert.Equal<string list>([ "enter"; "read"; "restore" ], List.ofSeq log)

[<Fact>]
let ``a key already decoded is handed out without raw mode`` () =
    let entered = ref 0
    let raw () =
        entered.Value <- entered.Value + 1
        ignore
    let read = Tty.readKey raw (InputSource.scripted [ bytes "ab" ])
    read () |> ignore
    read () |> ignore
    Assert.Equal(1, entered.Value)

[<Fact>]
let ``raw mode is put back when reading fails`` () =
    let restored = ref false
    let raw () = fun () -> restored.Value <- true
    let source = { Read = fun _ -> failwith "read failed" }
    let read = Tty.readKey raw source
    Assert.Throws<Exception>(fun () -> read () |> ignore) |> ignore
    Assert.True restored.Value

// ---- the input -------------------------------------------------------------------------------------------

[<Fact>]
let ``with a terminal the keys come from it and lines from stdin`` () =
    let input =
        Tty.input (Some(InputSource.scripted [ bytes "\u001b[A" ], noRaw)) None (fun () -> Some "line")
    Assert.True input.IsInputTty
    Assert.Equal(Some Key.Up, input.ReadKey())
    Assert.Equal(Some "line", input.ReadLine())

[<Fact>]
let ``without a terminal there are no keys`` () =
    let input = Tty.input None None (fun () -> None)
    Assert.False input.IsInputTty
    Assert.Equal(None, input.ReadKey())

[<Fact>]
let ``TERM=dumb is not a terminal to ask on`` () =
    let input = Tty.input (Some(InputSource.scripted [], noRaw)) (Some "dumb") (fun () -> None)
    Assert.False input.IsInputTty

// ---- asking the terminal ------------------------------------------------------------------------------------

/// `Tty.ask` with these steps as the terminal: the answer, and what happened in order.
let private asked (timeoutMs: int) (steps: ScriptStep list) : string * string list =
    let log = Collections.Generic.List<string>()
    let raw () =
        log.Add "raw"
        fun () -> log.Add "restored"
    let answer =
        Tty.ask raw (InputSource.scripted steps) (fun q -> log.Add("sent " + q)) timeoutMs "who?" (fun a -> a.EndsWith '!')
    answer, List.ofSeq log

[<Fact>]
let ``an answer split over reads is read up to its end, in raw mode`` () =
    let answer, log = asked 10000 [ bytes "it's "; bytes "me"; bytes "!"; bytes "x" ]
    Assert.Equal("it's me!", answer)
    Assert.Equal<string list>([ "raw"; "sent who?"; "restored" ], log)

[<Fact>]
let ``a terminal that stops answering gives what came`` () =
    Assert.Equal(("it's", [ "raw"; "sent who?"; "restored" ]), asked 10000 [ bytes "it's"; ScriptStep.Pause; bytes " late!" ])
    Assert.Equal("", fst (asked 10000 [ ScriptStep.Pause ]))
    Assert.Equal("it's", fst (asked 10000 [ bytes "it's" ]))

[<Fact>]
let ``raw mode ends when asking fails`` () =
    let mutable restored = false
    Assert.Throws<IO.IOException>(fun () ->
        Tty.ask (fun () -> fun () -> restored <- true) (InputSource.scripted []) (fun _ -> raise (IO.IOException())) 1000 "" (fun _ -> true)
        |> ignore)
    |> ignore
    Assert.True restored
