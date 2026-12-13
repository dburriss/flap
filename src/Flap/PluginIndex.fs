namespace Flap

open System
open Flexi.Json

/// The record of managed plugins (`index.json`), the describe cache and the describe step. Public only because
/// `Plugins.IndexEntry` is this type; use that name, and `Plugins.readIndex` and friends.
module PluginIndex =

    open PluginScan

    /// A managed plugin as `index.json` records it (written when it is installed or upgraded).
    type IndexEntry =
        { /// The plugin name.
          Name: string
          /// The file that runs.
          Path: string
          /// Where it came from (the installer's own text: a path, a URL).
          Source: string
          Version: string option
          /// The reference it is pinned to (`--pin`), when it is.
          Pin: string option
          /// What `--flap-describe` printed when it was installed: the envelope text.
          Describe: string option
          /// The `Installer.Id` that put it there: `upgrade` and `remove` use that installer. `None` in an index
          /// written before installers had ids; the installer that recognises `Source` is used then.
          Installer: string option
          /// What the installer recorded in `Fetched.State`.
          State: (string * string) list }

    let private cacheVersion = 1

    let private strOpt (s: string option) = match s with Some s -> JsonValue.String s | None -> JsonValue.Null

    // A describe answer embedded as JSON (or null when it is not JSON), and back to text.
    let private embed (text: string option) : JsonValue =
        match text |> Option.bind (fun t -> JsonValue.TryParse t) with
        | Some v -> v
        | None -> JsonValue.Null
    let private unembed (props: (string * JsonValue) array) : string option =
        prop "describe" props |> Option.map (fun v -> v.ToString false)

    let internal readIndex (env: PluginEnv) (o: PluginHostOptions) : IndexEntry list =
        indexRecords env o
        |> List.choose (fun p ->
            match strProp "name" p, strProp "path" p with
            | Some name, Some path ->
                let state =
                    match prop "state" p with
                    | Some(JsonValue.Record kvs) -> kvs |> Array.choose (fun (k, v) -> match v with JsonValue.String s -> Some(k, s) | _ -> None) |> List.ofArray
                    | _ -> []
                Some
                    { Name = name
                      Path = path
                      Source = defaultArg (strProp "source" p) ""
                      Version = strProp "version" p
                      Pin = strProp "pin" p
                      Describe = unembed p
                      Installer = strProp "installer" p
                      State = state }
            | _ -> None)

    let internal writeIndex (env: PluginEnv) (o: PluginHostOptions) (entries: IndexEntry list) : Result<unit, string> =
        match indexPath env o with
        | None -> Error "there is no managed plugin folder"
        | Some path ->
            let entry (e: IndexEntry) =
                JsonValue.Record
                    [| "name", JsonValue.String e.Name
                       "path", JsonValue.String e.Path
                       "source", JsonValue.String e.Source
                       "version", strOpt e.Version
                       "pin", strOpt e.Pin
                       "installer", strOpt e.Installer
                       "state", (if e.State.IsEmpty then JsonValue.Null else JsonValue.Record(e.State |> List.map (fun (k, v) -> k, JsonValue.String v) |> Array.ofList))
                       "describe", embed e.Describe |]
            let doc =
                JsonValue.Record
                    [| "indexVersion", JsonValue.Integer(int64 indexVersion)
                       "plugins", JsonValue.Array(entries |> List.map entry |> Array.ofList) |]
            try
                env.WriteFile path (doc.ToString true + "\n")
                Ok()
            with e ->
                Error(e.Message)

    // One cache line: a file as it was when it was described, and what it answered (None: no valid answer).
    type internal CacheEntry = { CPath: string; CStamp: FileStamp; CDescribe: string option }

    let internal readCache (env: PluginEnv) (o: PluginHostOptions) : CacheEntry list =
        match cachePath env o |> Option.bind env.ReadFile |> Option.bind (fun t -> JsonValue.TryParse t) with
        | Some(JsonValue.Record root) when intProp "cacheVersion" root = Some(int64 cacheVersion) ->
            records (listProp "entries" root)
            |> List.choose (fun p ->
                match strProp "path" p, intProp "size" p, intProp "modified" p with
                | Some path, Some size, Some modified ->
                    Some { CPath = path; CStamp = { Size = size; Modified = modified }; CDescribe = unembed p }
                | _ -> None)
        | _ -> []

    // Best effort: a cache that cannot be written only costs a describe next time.
    let internal writeCache (env: PluginEnv) (o: PluginHostOptions) (entries: CacheEntry list) : unit =
        match cachePath env o with
        | None -> ()
        | Some path ->
            let entry (e: CacheEntry) =
                JsonValue.Record
                    [| "path", JsonValue.String e.CPath
                       "size", JsonValue.Integer e.CStamp.Size
                       "modified", JsonValue.Integer e.CStamp.Modified
                       "describe", embed e.CDescribe |]
            let doc =
                JsonValue.Record
                    [| "cacheVersion", JsonValue.Integer(int64 cacheVersion)
                       "entries", JsonValue.Array(entries |> List.map entry |> Array.ofList) |]
            try env.WriteFile path (doc.ToString true + "\n") with _ -> ()

    // A describe answer is used only when it is a valid envelope written for this host.
    let internal accept (o: PluginHostOptions) (text: string) : PluginInfo option =
        match Plugin.ofEnvelope text with
        | Ok info when info.Host = o.App || info.Host = "*" -> Some info
        | _ -> None

    // Run `<plugin> --flap-describe` (stdin closed, with a timeout): the answer when it is a valid envelope for this host.
    let internal ask (env: PluginEnv) (o: PluginHostOptions) (p: DiscoveredPlugin) : string option =
        match launch env p [ "--flap-describe" ] with
        | Ok(program, args) ->
            match env.Capture program args [] o.DescribeTimeout with
            | Ok text -> accept o text |> Option.map (fun _ -> text)
            | Error _ -> None
        | Error _ -> None

    // `describe`, and with `canAsk` false only what the index and the cache already know: no plugin is started
    // and nothing is written.
    let private describeWith (canAsk: bool) (env: PluginEnv) (o: PluginHostOptions) (plugins: DiscoveredPlugin list) : DiscoveredPlugin list =
        let index = readIndex env o
        let cache = readCache env o
        let fresh = System.Collections.Generic.List<CacheEntry>()
        let one (p: DiscoveredPlugin) : DiscoveredPlugin =
            let fromIndex =
                match p.Source with
                | Managed -> index |> List.tryFind (fun (e: IndexEntry) -> e.Path = p.Path && e.Describe.IsSome)
                | _ -> None
            match fromIndex with
            | Some e -> { p with Description = accept o e.Describe.Value }
            | None ->
                match env.Stat p.Path with
                | None -> p
                | Some stamp ->
                    match cache |> List.tryFind (fun c -> c.CPath = p.Path && c.CStamp = stamp) with
                    | Some c -> { p with Description = c.CDescribe |> Option.bind (accept o) }
                    | None when not canAsk -> p
                    | None ->
                        let answer = ask env o p
                        fresh.Add { CPath = p.Path; CStamp = stamp; CDescribe = answer }
                        { p with Description = answer |> Option.bind (accept o) }
        let described = plugins |> List.map one
        if fresh.Count > 0 then
            let replaced = fresh |> Seq.map (fun c -> c.CPath) |> Set.ofSeq
            writeCache env o ((cache |> List.filter (fun c -> not (replaced.Contains c.CPath))) @ List.ofSeq fresh)
        described

    let internal describe (env: PluginEnv) (o: PluginHostOptions) (plugins: DiscoveredPlugin list) : DiscoveredPlugin list =
        describeWith true env o plugins

    // The descriptions already on record (the index, the describe cache), without starting any plugin: running a
    // plugin must not run another program just to ask what it is.
    let internal known (env: PluginEnv) (o: PluginHostOptions) (plugins: DiscoveredPlugin list) : DiscoveredPlugin list =
        describeWith false env o plugins

    let internal discoverWith (env: PluginEnv) (o: PluginHostOptions) : DiscoveredPlugin list = scan env o |> describe env o
