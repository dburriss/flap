/// The data the explorer ships with: 240 log entries made by arithmetic, so every run (and every test) sees the same
/// ones. No random numbers, no clock, no files.
module Flap.Explorer.Data

type Level =
    | Debug
    | Info
    | Warn
    | Error

module Level =
    let all = [ Debug; Info; Warn; Error ]

    let name (level: Level) : string =
        match level with
        | Debug -> "debug"
        | Info -> "info"
        | Warn -> "warn"
        | Error -> "error"

    let names: string list = all |> List.map name

    let tryParse (text: string) : Level option =
        all |> List.tryFind (fun l -> name l = text.Trim().ToLowerInvariant())

type Entry =
    { Id: int
      Time: string
      Level: Level
      Service: string
      Message: string }

/// A service and how many entries it has, and how many of them are errors.
type ServiceRow = { Service: string; Total: int; Errors: int }

let private serviceNames = [| "api"; "auth"; "billing"; "search"; "worker" |]

let private messages =
    [| "request handled in 12 ms"
       "cache miss for key user:42"
       "token refreshed"
       "retrying after a timeout"
       "connection pool at 80%"
       "invoice 1042 created"
       "index rebuilt: 5 shards"
       "job queue is empty"
       "rate limit reached for 10.0.0.7"
       "payment declined (card expired)"
       "réindexation terminée ✔"
       "disk usage above the limit" |]

let private two (n: int) : string = n.ToString("00")

let private levelOf (i: int) : Level =
    match (i * 7 + i / 5) % 11 with
    | 0
    | 1 -> Error
    | 2
    | 3
    | 4 -> Warn
    | 5
    | 6
    | 7
    | 8 -> Info
    | _ -> Debug

let entries: Entry list =
    [ for i in 0..239 ->
          let seconds = i * 13
          { Id = i + 1
            Time = two (8 + seconds / 3600 % 16) + ":" + two (seconds / 60 % 60) + ":" + two (seconds % 60)
            Level = levelOf i
            Service = serviceNames.[(i * 3 + i / 7) % serviceNames.Length]
            Message = messages.[(i * 5 + i / 3) % messages.Length] } ]

let services: ServiceRow list =
    [ for s in serviceNames ->
          let own = entries |> List.filter (fun e -> e.Service = s)
          { Service = s
            Total = own.Length
            Errors = own |> List.filter (fun e -> e.Level = Error) |> List.length } ]

/// The cells of one entry as text, in column order: the same for the table in the UI and the output of `list`.
let cells (e: Entry) : string list = [ string e.Id; e.Time; Level.name e.Level; e.Service; e.Message ]

/// The entries at this level (all when `None`) that contain `text` in any cell, ignoring case.
let matching (level: Level option) (text: string) (items: Entry list) : Entry list =
    let needle = text.Trim().ToLowerInvariant()

    items
    |> List.filter (fun e ->
        (match level with
         | Some l -> e.Level = l
         | None -> true)
        && (needle = ""
            || cells e |> List.exists (fun c -> c.ToLowerInvariant().Contains needle)))
