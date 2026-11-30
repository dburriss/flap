open Flap

/// Shows the Flap.Console table, progress bar and spinner. On a pipe it prints plain static lines.
let demo () =
    let term = Flap.Console.Terminal.system ()

    let done' =
        Flap.Console.Style.renderIf term.SupportsColour (Flap.Console.Style.empty |> Flap.Console.Style.fg Flap.Console.Green) "done"

    let table =
        Flap.Console.Table.empty
        |> Flap.Console.Table.column "Feature"
        |> Flap.Console.Table.column "Status"
        |> Flap.Console.Table.row [ "Tables"; done' ]
        |> Flap.Console.Table.row [ "Progress bars"; done' ]
        |> Flap.Console.Table.row [ "Spinners"; done' ]

    term.Write(Flap.Console.Table.render table (term.Width()) + "\n")

    let report = Flap.Console.Driver.progress term (Flap.Console.Progress.bar |> Flap.Console.Progress.withLabel "Copy")
    for i in 0..10 do
        report (float i / 10.0)
        System.Threading.Thread.Sleep 40

    // One run of each built-in spinner, one after the other.
    for name, spinner in
        [ "dots", Flap.Console.Spinner.dots
          "line", Flap.Console.Spinner.line
          "arrow", Flap.Console.Spinner.arrow
          "ascii", Flap.Console.Spinner.ascii ] do
        Flap.Console.Driver.run term spinner ("Spinner: " + name) (fun () -> System.Threading.Thread.Sleep 1200)

[<EntryPoint>]
let main argv =
    let cmd =
        Command.create "sample"
        |> Command.version "0.1.0"
        |> Command.about "Flap sample (Native AOT)"
        |> Command.arg (Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.help "Who to greet" |> Arg.defaultValue "world")
        |> Command.arg (Arg.create "loud" |> Arg.short 'l' |> Arg.long "loud" |> Arg.flag |> Arg.help "Shout")
        |> Command.arg (Arg.create "demo" |> Arg.long "demo" |> Arg.flag |> Arg.help "Show the Flap.Console table, progress bar and spinner")
        |> Command.arg (Arg.create "times" |> Arg.short 't' |> Arg.long "times" |> Arg.defaultValue "1" |> Arg.validate (fun s -> Value.int s |> Result.map ignore))

    let m = cmd |> Command.parse (List.ofArray argv)
    let name = Matches.getString "name" m
    if Matches.flag "demo" m then
        demo ()
        0
    else
    match Matches.tryInt "times" m with
    | Error e ->
        System.Console.Error.WriteLine("error: " + e)
        2
    | Ok t ->
        let times = t |> Option.defaultValue 1
        for _ in 1..times do
            let msg = "Hello, " + name + "!"
            System.Console.WriteLine(if Matches.flag "loud" m then msg.ToUpperInvariant() else msg)
        0
