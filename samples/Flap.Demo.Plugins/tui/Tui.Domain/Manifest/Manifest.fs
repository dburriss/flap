namespace Tui.Domain

/// The two ways a manifest can be written.
type ManifestFormat =
    | Yaml
    | Json

/// A service's deployment manifest, written as YAML or JSON. The same document either way; the text is built
/// here, so the domain decides what a manifest holds and the CLI only highlights it.
module Manifest =

    let formatName (f: ManifestFormat) : string =
        match f with
        | Yaml -> "YAML"
        | Json -> "JSON"

    let toggle (f: ManifestFormat) : ManifestFormat =
        match f with
        | Yaml -> Json
        | Json -> Yaml

    let fileName (f: ManifestFormat) (s: Service) : string =
        s.Name + (if f = Yaml then ".yaml" else ".json")

    // A small tree, so YAML and JSON are written from one description.
    type private Node =
        | Str of string
        | Num of int
        | Bool of bool
        | Obj of (string * Node) list
        | Arr of Node list

    let private document (s: Service) : Node =
        Obj
            [ "apiVersion", Str "fleet/v1"
              "kind", Str "Service"
              "metadata", Obj [ "name", Str s.Name; "owner", Str s.Owner; "region", Str s.Region ]
              "spec",
              Obj
                  [ "image", Str("registry.example/" + s.Name + ":" + s.Version)
                    "replicas", Num s.Replicas
                    "port", Num s.Port
                    "healthCheck", Obj [ "path", Str "/healthz"; "intervalSeconds", Num 10; "timeoutMs", Num 500 ]
                    "rollout", Obj [ "strategy", Str "rolling"; "maxUnavailable", Num 1; "canary", Bool(s.Replicas >= 4) ]
                    "env",
                    Arr
                        [ Obj [ "name", Str "LOG_LEVEL"; "value", Str "info" ]
                          Obj [ "name", Str "REGION"; "value", Str s.Region ] ] ]
              "status", Obj [ "state", Str(Status.name s.Status); "latencyMs", Num s.LatencyMs ] ]

    let private scalar (quote: bool) (n: Node) : string =
        match n with
        | Str t -> if quote then "\"" + t + "\"" else t
        | Num i -> string i
        | Bool b -> if b then "true" else "false"
        | Obj _
        | Arr _ -> ""

    let rec private yamlLines (indent: string) (node: Node) : string list =
        match node with
        | Obj pairs ->
            pairs
            |> List.collect (fun (key, value) ->
                match value with
                | Obj _ -> (indent + key + ":") :: yamlLines (indent + "  ") value
                | Arr _ -> (indent + key + ":") :: yamlLines (indent + "  ") value
                | _ -> [ indent + key + ": " + scalar false value ])
        | Arr items ->
            items
            |> List.collect (fun item ->
                match yamlLines (indent + "  ") item with
                | first :: rest -> (indent + "- " + first.TrimStart()) :: rest
                | [] -> [])
        | _ -> [ indent + scalar false node ]

    let rec private jsonText (indent: string) (node: Node) : string =
        let inner = indent + "  "

        match node with
        | Obj pairs ->
            let body = pairs |> List.map (fun (k, v) -> inner + "\"" + k + "\": " + jsonText inner v)
            "{\n" + String.concat ",\n" body + "\n" + indent + "}"
        | Arr items ->
            let body = items |> List.map (fun v -> inner + jsonText inner v)
            "[\n" + String.concat ",\n" body + "\n" + indent + "]"
        | _ -> scalar true node

    /// The manifest of a service in a format, as lines with no styling.
    let lines (format: ManifestFormat) (s: Service) : string list =
        match format with
        | Yaml -> ("# " + fileName Yaml s) :: yamlLines "" (document s)
        | Json -> (jsonText "" (document s)).Split('\n') |> List.ofArray

    /// The manifest as one text.
    let text (format: ManifestFormat) (s: Service) : string = String.concat "\n" (lines format s)
