namespace Demo.Cli

open System.Collections.Generic
open Flap.Console
open Demo.Domain

/// What setup shows while it works, on a `Terminal`: a bar across the default plugins and a spinner per plugin
/// while it installs (one block, redrawn in place). Without a terminal the group prints plain lines instead.
type SetupStatus =
    { Progress: SetupProgress
      /// Run something that writes to the terminal itself (`dotnet tool update`) with the block cleared.
      Suspend: (unit -> int) -> int }

module SetupStatus =

    let private firstLine (text: string) =
        match text.Trim().Split('\n') with
        | [||] -> ""
        | lines -> lines.[0].TrimEnd('\r')

    let private from (p: DefaultPlugin) =
        p.Source + (match p.Pin with Some pin -> " (" + pin + ")" | None -> "")

    /// A status drawn on `term` (pass `Terminal.stderr ()`, so stdout stays for data).
    let create (term: Terminal) : SetupStatus =
        let group: Driver.Group option ref = ref None
        let bar: Driver.TaskHandle option ref = ref None
        let spinners = Dictionary<string, Driver.TaskHandle>()
        let failed = ref 0
        let step () = bar.Value |> Option.iter (fun b -> Driver.incBy b 1L)
        let withGroup f = group.Value |> Option.iter f
        let progress: SetupProgress =
            { Begin =
                fun plugins ->
                    let g = Driver.group term
                    group.Value <- Some g
                    bar.Value <- Some(Driver.addTask g (Line.template "{msg} {bar} {pos}/{len}") "default plugins" (Some(int64 plugins.Length)))
              Installing =
                fun p -> withGroup (fun g -> spinners.[p.Name] <- Driver.addSpinner g ("installing " + p.Name + " from " + from p))
              Installed =
                fun p ->
                    match spinners.TryGetValue p.Name with
                    | true, h -> Driver.finish h ("installed " + p.Name)
                    | _ -> ()
                    step ()
              Skipped =
                fun p ->
                    withGroup (fun g ->
                        if term.IsTty then
                            Driver.finish (Driver.addSpinner g p.Name) (p.Name + " is already installed")
                        else
                            Driver.println g ("done: " + p.Name + " is already installed"))
                    step ()
              Failed =
                fun p reason ->
                    match spinners.TryGetValue p.Name with
                    | true, h -> Driver.failTask h (p.Name + ": " + firstLine reason)
                    | _ -> ()
                    // On a terminal the line is cut to its width: the whole reason goes above the block.
                    if term.IsTty then withGroup (fun g -> Driver.println g (p.Name + ": " + reason))
                    failed.Value <- failed.Value + 1
                    step ()
              End =
                fun () ->
                    bar.Value
                    |> Option.iter (fun b ->
                        if failed.Value = 0 then Driver.finish b "default plugins"
                        else Driver.failTask b ("default plugins (" + string failed.Value + " failed)"))
                    withGroup Driver.dispose
                    group.Value <- None
                    bar.Value <- None
                    failed.Value <- 0 }
        { Progress = progress
          Suspend =
            fun work ->
                match group.Value with
                | Some g -> Driver.suspend g work
                | None -> work () }
