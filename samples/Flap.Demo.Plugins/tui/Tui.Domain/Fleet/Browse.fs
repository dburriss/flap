namespace Tui.Domain

/// The columns a fleet can be listed and sorted by.
[<RequireQualifiedAccess>]
type ServiceColumn =
    | Name
    | Region
    | Health
    | Latency
    | Version

/// How fast a service answers.
type Speed =
    | Fast
    | Fair
    | Slow
    | NoAnswer

/// Counts of a list of services by status.
type Summary =
    { Total: int
      Healthy: int
      Degraded: int
      Down: int }

/// Looking at the fleet: filtering, sorting, summing up and describing a service. Pure.
module Browse =

    let columns = [ ServiceColumn.Name; ServiceColumn.Region; ServiceColumn.Health; ServiceColumn.Latency; ServiceColumn.Version ]

    let columnName (c: ServiceColumn) : string =
        match c with
        | ServiceColumn.Name -> "Service"
        | ServiceColumn.Region -> "Region"
        | ServiceColumn.Health -> "Status"
        | ServiceColumn.Latency -> "Latency"
        | ServiceColumn.Version -> "Version"

    /// The text of a column for a service, as a table shows it.
    let cell (c: ServiceColumn) (s: Service) : string =
        match c with
        | ServiceColumn.Name -> s.Name
        | ServiceColumn.Region -> s.Region
        | ServiceColumn.Health -> Status.name s.Status
        | ServiceColumn.Latency -> if s.Status = Down then "-" else string s.LatencyMs + " ms"
        | ServiceColumn.Version -> s.Version

    /// How two services compare by a column: names and regions as text, statuses worst first, latency as a number
    /// (a service that is down is the slowest), versions as versions.
    let compareBy (c: ServiceColumn) (a: Service) (b: Service) : int =
        match c with
        | ServiceColumn.Name -> compare a.Name b.Name
        | ServiceColumn.Region -> compare a.Region b.Region
        | ServiceColumn.Health -> compare (Status.severity a.Status) (Status.severity b.Status)
        | ServiceColumn.Latency ->
            let key (s: Service) = if s.Status = Down then System.Int32.MaxValue else s.LatencyMs
            compare (key a) (key b)
        | ServiceColumn.Version -> Version.compare a.Version b.Version

    /// The services with this status (all of them for `None`).
    let withStatus (status: Status option) (services: Service list) : Service list =
        match status with
        | Some st -> services |> List.filter (fun s -> s.Status = st)
        | None -> services

    let summary (services: Service list) : Summary =
        let count st = services |> List.filter (fun s -> s.Status = st) |> List.length

        { Total = List.length services
          Healthy = count Healthy
          Degraded = count Degraded
          Down = count Down }

    let speed (s: Service) : Speed =
        if s.Status = Down then NoAnswer
        elif s.LatencyMs < 80 then Fast
        elif s.LatencyMs < 200 then Fair
        else Slow

    let speedName (sp: Speed) : string =
        match sp with
        | Fast -> "fast"
        | Fair -> "fair"
        | Slow -> "slow"
        | NoAnswer -> "no answer"

    /// The facts the detail view shows, as (label, value) pairs, in order.
    let facts (s: Service) : (string * string) list =
        [ "Status", Status.name s.Status
          "Region", s.Region
          "Latency", (if s.Status = Down then "no answer" else string s.LatencyMs + " ms (" + speedName (speed s) + ")")
          "Version", s.Version
          "Replicas", string s.Replicas
          "Owner", s.Owner
          "Port", string s.Port ]

    /// What needs doing about a service, if anything: the advice line of the detail view.
    let advice (s: Service) : string =
        match s.Status, speed s with
        | Down, _ -> "Down: no replicas answer. Deploy a fixed version or roll back."
        | Degraded, _ -> "Degraded: answering slowly. Check the latest deploy."
        | Healthy, Slow -> "Healthy but slow."
        | Healthy, _ -> "Nothing to do."
