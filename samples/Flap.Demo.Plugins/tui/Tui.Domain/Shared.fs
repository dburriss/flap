namespace Tui.Domain

/// How a service is doing.
type Status =
    | Healthy
    | Degraded
    | Down

module Status =

    let all = [ Healthy; Degraded; Down ]

    let name (s: Status) : string =
        match s with
        | Healthy -> "healthy"
        | Degraded -> "degraded"
        | Down -> "down"

    let names: string list = all |> List.map name

    let tryParse (text: string) : Status option =
        all |> List.tryFind (fun s -> name s = text.Trim().ToLowerInvariant())

    /// Worst first when sorted: what needs attention comes to the top.
    let severity (s: Status) : int =
        match s with
        | Down -> 0
        | Degraded -> 1
        | Healthy -> 2

/// A service in the fleet.
type Service =
    { Name: string
      Region: string
      Status: Status
      LatencyMs: int
      Version: string
      Replicas: int
      Owner: string
      Port: int }

/// The port: where the fleet comes from. The CLI passes the sample fleet; a real tool would pass one that asks an
/// inventory service. A record of functions, so a test passes its own.
type Fleet = { Services: unit -> Service list }

/// The regions a service can run in.
module Regions =

    let all = [ "eu-west"; "eu-north"; "us-east"; "us-west"; "ap-south" ]

/// `major.minor.patch` versions: parsing and comparing. Nothing else (no pre-release tags).
module Version =

    let tryParse (text: string) : (int * int * int) option =
        match text.Trim().Split('.') with
        | [| a; b; c |] ->
            let digits (s: string) = s <> "" && s |> Seq.forall (fun c -> c >= '0' && c <= '9') && s.Length <= 6

            if digits a && digits b && digits c then
                Some(int a, int b, int c)
            else
                None
        | _ -> None

    let compare (a: string) (b: string) : int =
        match tryParse a, tryParse b with
        | Some x, Some y -> Operators.compare x y
        | Some _, None -> 1
        | None, Some _ -> -1
        | None, None -> Operators.compare a b

    /// The next patch version: `1.4.2` -> `1.4.3`. A version that does not parse is returned as it is.
    let nextPatch (text: string) : string =
        match tryParse text with
        | Some(a, b, c) -> string a + "." + string b + "." + string (c + 1)
        | None -> text
