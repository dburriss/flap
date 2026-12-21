namespace Flap.Plugins.Dotnet

open System
open System.IO
open System.IO.Compression
open System.Net.Http
open System.Runtime.InteropServices
open Flexi.Json
open Flap

/// Installing a plugin from a GitHub release: `app plugin install gh:owner/app-foo`.
module GitHub =

    /// What the installer needs from the outside, so a test replaces it. See `GitHub.defaults`.
    type Options =
        { /// The GitHub API, `https://api.github.com`; set it for GitHub Enterprise (`https://host/api/v3`).
          ApiBase: string
          /// The CPU the plugin must run on; it picks the release asset.
          Arch: Architecture
          /// `Get url headers`: the bytes at the URL, or why not. May block.
          Get: string -> (string * string) list -> Result<byte[], string>
          /// Write a file; may raise.
          WriteBytes: string -> byte[] -> unit }

    // ---- the source: gh:owner/repo ----

    let private prefix = "gh:"

    /// `<prefix>owner/repo[#plugin]` as (owner, repo, plugin); `None` for anything else. The `#plugin` part names the
    /// plugin when one release holds several (`gh:acme/tools#foo` installs `app-foo` from it). Both installers read
    /// their source with it.
    let internal parseSourceNamedWith (prefix: string) (source: string) : (string * string * string option) option =
        if source.StartsWith(prefix, StringComparison.Ordinal) then
            let repoPart, plugin =
                match source.Substring(prefix.Length).Split('#') with
                | [| r |] -> Some r, None
                | [| r; p |] when p <> "" -> Some r, Some p
                | _ -> None, None
            match repoPart |> Option.map (fun r -> r.Split('/')) with
            | Some [| owner; repo |] when owner <> "" && repo <> "" -> Some(owner, repo, plugin)
            | _ -> None
        else
            None

    /// `gh:owner/repo[#plugin]` as (owner, repo, plugin); `None` for anything else.
    let internal parseSourceNamed (source: string) : (string * string * string option) option = parseSourceNamedWith prefix source

    /// `gh:owner/repo` as (owner, repo); `None` for anything else, a `#plugin` included.
    let internal parseSource (source: string) : (string * string) option =
        match parseSourceNamed source with
        | Some(owner, repo, None) -> Some(owner, repo)
        | _ -> None

    // ---- the release ----

    type internal Asset = { Name: string; Url: string }

    /// The assets of a release as the API describes it (`releases/latest` or `releases/tags/<tag>`).
    let internal parseRelease (json: string) : Result<Asset list, string> =
        let prop (name: string) (v: JsonValue) =
            match v with
            | JsonValue.Record props -> props |> Array.tryFind (fun (k, _) -> k = name) |> Option.map snd
            | _ -> None
        let text (v: JsonValue option) = match v with Some(JsonValue.String s) -> Some s | _ -> None
        match JsonValue.TryParse json with
        | None -> Error "the release is not valid JSON"
        | Some release ->
            match prop "assets" release with
            | Some(JsonValue.Array items) ->
                Ok(
                    items
                    |> Array.choose (fun a ->
                        match text (prop "name" a), text (prop "url" a) with
                        | Some name, Some url -> Some { Name = name; Url = url }
                        | _ -> None)
                    |> List.ofArray
                )
            | _ -> Error "the release lists no assets"

    /// The tag of a release (`v1.2.0`), when it has one, under the key the source calls it (`tag_name` in the API,
    /// `tagName` in `gh release view --json`).
    let internal tagOf (key: string) (json: string) : string option =
        match JsonValue.TryParse json with
        | Some(JsonValue.Record props) ->
            match props |> Array.tryFind (fun (k, _) -> k = key) with
            | Some(_, JsonValue.String tag) when tag <> "" -> Some tag
            | _ -> None
        | _ -> None

    /// What a release says: its tag, when it has one, and its assets.
    type internal Release = { Tag: string option; Assets: Asset list }

    /// A release from the JSON either source gives (the assets are `name` and `url` in both).
    let internal releaseOf (tagKey: string) (json: string) : Result<Release, string> =
        parseRelease json |> Result.map (fun assets -> { Tag = tagOf tagKey json; Assets = assets })

    // ---- choosing the asset for this machine ----

    type internal Kind =
        | Raw
        | Zip
        | TarGz

    let private notBinaries =
        [ ".sha256"; ".sha512"; ".sha1"; ".md5"; ".sig"; ".asc"; ".pem"; ".crt"; ".pub"; ".minisig"; ".txt"; ".md"
          ".json"; ".jsonl"; ".sbom"; ".yml"; ".yaml"; ".sh"; ".ps1"; ".deb"; ".rpm"; ".msi"; ".pkg"; ".dmg"; ".apk"
          ".nupkg"; ".bz2"; ".xz"; ".7z" ]

    let private kindOf (name: string) : Kind option =
        let n = name.ToLowerInvariant()
        if n.EndsWith ".zip" then Some Zip
        elif n.EndsWith ".tar.gz" || n.EndsWith ".tgz" then Some TarGz
        elif notBinaries |> List.exists n.EndsWith then None
        else Some Raw

    // The words of an asset name: `app-foo-1.2-linux_x86_64.tar.gz` is app foo 1 2 linux x64 tar gz.
    let private tokens (name: string) : string list =
        name.ToLowerInvariant().Replace("x86_64", "x64").Replace("x86-64", "x64").Split([| '-'; '_'; '.' |], StringSplitOptions.RemoveEmptyEntries)
        |> List.ofArray

    let private osWords (os: Os) =
        match os with
        | Os.Linux -> [ "linux" ]
        | Os.MacOs -> [ "osx"; "macos"; "darwin"; "mac" ]
        | Os.Windows -> [ "win"; "windows"; "win32" ]

    let private archWords (arch: Architecture) =
        match arch with
        | Architecture.X64 -> [ "x64"; "amd64" ]
        | Architecture.Arm64 -> [ "arm64"; "aarch64" ]
        | Architecture.X86 -> [ "x86"; "i386"; "i686" ]
        | Architecture.Arm -> [ "arm"; "armv7"; "armhf" ]
        | other -> [ other.ToString().ToLowerInvariant() ]

    /// The one asset built for this OS and CPU, with how to unpack it, or why there is not exactly one.
    /// `stem` is the plugin's file name (`app-foo`), which breaks a tie between several matches.
    let internal pickAsset (os: Os) (arch: Architecture) (stem: string) (assets: Asset list) : Result<Asset * Kind, string> =
        let osw, archw = osWords os, archWords arch
        let matching =
            assets
            |> List.choose (fun a ->
                match kindOf a.Name with
                | Some kind when (let t = tokens a.Name in osw |> List.exists (fun w -> List.contains w t) && archw |> List.exists (fun w -> List.contains w t)) ->
                    Some(a, kind)
                | _ -> None)
        let named = matching |> List.filter (fun (a, _) -> a.Name.ToLowerInvariant().Contains(stem.ToLowerInvariant()))
        match (if named.IsEmpty then matching else named) with
        | [ one ] -> Ok one
        | [] ->
            let available = assets |> List.map (fun a -> a.Name) |> String.concat ", "
            let listed = if available = "" then "none" else available
            Error("no release asset is for " + string os + " on " + string arch + " (assets: " + listed + ")")
        | many ->
            let names = many |> List.map (fun (a, _) -> a.Name) |> String.concat ", "
            Error("more than one release asset is for " + string os + " on " + string arch + ": " + names)

    // ---- unpacking ----

    // The name a plugin file has without `.exe` / `.cmd` / `.bat`: `app-foo.exe` is `app-foo`.
    let private stemOf (fileName: string) : string =
        let lower = fileName.ToLowerInvariant()
        match [ ".exe"; ".cmd"; ".bat" ] |> List.tryFind lower.EndsWith with
        | Some e -> fileName.Substring(0, fileName.Length - e.Length)
        | None -> fileName

    // The file of an archive that is the plugin: the one named like it, or the only file there is.
    let private choose (fileName: string) (files: (string * 'a) list) : Result<'a, string> =
        let stem = stemOf fileName
        let baseName (n: string) = stemOf (Path.GetFileName n)
        match files |> List.filter (fun (n, _) -> baseName n = stem) with
        | [ (_, one) ] -> Ok one
        | _ ->
            match files with
            | [ (_, only) ] -> Ok only
            | _ -> Error $"the archive has no file named '{stem}'"

    let private readAll (s: Stream) : byte[] =
        use m = new MemoryStream()
        s.CopyTo m
        m.ToArray()

    /// The bytes of the plugin out of a downloaded asset.
    let internal unpack (kind: Kind) (fileName: string) (bytes: byte[]) : Result<byte[], string> =
        match kind with
        | Raw -> Ok bytes
        | Zip ->
            use zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read)
            zip.Entries
            |> Seq.filter (fun e -> e.Name <> "")
            |> Seq.map (fun e -> e.FullName, (use s = e.Open() in readAll s))
            |> List.ofSeq
            |> choose fileName
        | TarGz ->
            use gz = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress)
            use tar = new System.Formats.Tar.TarReader(gz)
            let files = Collections.Generic.List<string * byte[]>()
            let mutable entry = tar.GetNextEntry true
            while not (isNull entry) do
                if entry.EntryType = System.Formats.Tar.TarEntryType.RegularFile || entry.EntryType = System.Formats.Tar.TarEntryType.V7RegularFile then
                    files.Add((entry.Name, (if isNull entry.DataStream then [||] else readAll entry.DataStream)))
                entry <- tar.GetNextEntry true
            choose fileName (List.ofSeq files)

    // ---- the installer both sources share ----

    /// What is being installed, as the installer reads it.
    type internal Ref =
        { Env: PluginEnv
          Owner: string
          Repo: string
          Pin: string option }

    /// How a source gets what it has: the only part that differs between the installers.
    type internal Transport =
        { /// The release at the pin, or the latest one.
          Release: Ref -> Result<Release, string>
          /// The bytes of one asset of that release.
          Download: Ref -> Release -> Asset -> Result<byte[], string> }

    type internal Spec =
        { Id: string
          Label: string
          /// `gh:`: what a source starts with.
          Prefix: string
          /// Whether an owner, a repository or a tag may be used; `false` for one that cannot be.
          Safe: string -> bool
          Arch: Architecture
          WriteBytes: string -> byte[] -> unit
          Transport: Transport }

    let private join (os: Os) (dir: string) (file: string) : string =
        dir.TrimEnd([| '/'; '\\' |]) + (if os = Os.Windows then "\\" else "/") + file

    /// An installer that takes `<prefix>owner/repo`, reads its release and downloads the asset built for this OS and
    /// CPU (a plain file, a `.zip` or a `.tar.gz`) with `Spec.Transport`, and puts the plugin at `<folder>/<file>`,
    /// executable, with the release tag as its version.
    let internal assemble (s: Spec) : Installer =
        let shape = s.Prefix + "owner/repo[#plugin]"
        let parse (source: string) =
            parseSourceNamedWith s.Prefix source
            |> Option.filter (fun (owner, repo, plugin) -> s.Safe owner && s.Safe repo && plugin |> Option.forall s.Safe)
        let plan (_: PluginEnv) (source: string) : Result<InstallPlan, string> =
            match parse source with
            | Some(_, repo, plugin) -> Ok { Name = defaultArg plugin repo; Source = source }
            | None -> Error $"'{source}' is not {shape}"
        let fetch (env: PluginEnv) (req: FetchRequest) : Result<Fetched, string> =
            match parse req.Source with
            | None -> Error $"'{req.Source}' is not {shape}"
            | Some _ when req.Pin |> Option.exists (s.Safe >> not) -> Error $"'{req.Pin.Value}' is not a release tag"
            | Some(owner, repo, _) ->
                let r = { Env = env; Owner = owner; Repo = repo; Pin = req.Pin }
                let target = join env.Os req.Folder req.FileName
                let result =
                    s.Transport.Release r
                    |> Result.bind (fun release ->
                        pickAsset env.Os s.Arch (stemOf req.FileName) release.Assets
                        |> Result.map (fun picked -> release, picked))
                    |> Result.bind (fun (release, (asset, kind)) ->
                        s.Transport.Download r release asset
                        |> Result.bind (unpack kind req.FileName)
                        |> Result.map (fun bytes -> bytes, release.Tag))
                match result with
                | Error e -> Error e
                | Ok(bytes, tag) ->
                    try
                        s.WriteBytes target bytes
                        env.MakeExecutable target
                        let fetched = Fetched.create target req.Source
                        Ok(match tag with Some t -> Fetched.withVersion t fetched | None -> fetched)
                    with ex ->
                        Error ex.Message
        Installer.create s.Id s.Label (fun source -> source.StartsWith(s.Prefix, StringComparison.Ordinal)) fetch
        |> Installer.withPin
        |> Installer.withPlan plan

    // ---- the real thing ----

    let private client =
        lazy
            (let c = new HttpClient()
             c.Timeout <- TimeSpan.FromMinutes 5.0
             c.DefaultRequestHeaders.UserAgent.ParseAdd "flap-plugin-installer"
             c)

    let private get (url: string) (headers: (string * string) list) : Result<byte[], string> =
        try
            use request = new HttpRequestMessage(HttpMethod.Get, url)
            for name, value in headers do
                request.Headers.TryAddWithoutValidation(name, value) |> ignore
            use response = client.Value.Send(request)
            if response.IsSuccessStatusCode then
                use body = response.Content.ReadAsStream()
                Ok(readAll body)
            else
                Error $"{url} answered {int response.StatusCode} {response.ReasonPhrase}"
        with ex ->
            Error ex.Message

    /// The real GitHub (`api.github.com`), this machine's CPU, files on disk.
    let defaults : Options =
        { ApiBase = "https://api.github.com"
          Arch = RuntimeInformation.OSArchitecture
          Get = get
          WriteBytes = fun path bytes -> File.WriteAllBytes(path, bytes) }

    /// The installer for `gh:owner/repo`: it reads the latest release of the repository (or the release tagged
    /// `--pin`), downloads the asset built for this OS and CPU (a plain file, a `.zip` or a `.tar.gz`) and puts the
    /// plugin at `<folder>/app-<name>`, executable. `upgrade` installs the latest release again unless the plugin
    /// was installed with `--pin`. A `GITHUB_TOKEN` (or `GH_TOKEN`) variable is sent along, for private repositories
    /// and the rate limit. List it before `Installer.localFile` in `PluginHostOptions.installers`.
    let installer (o: Options) : Installer =
        let auth (env: PluginEnv) =
            match env.Env "GITHUB_TOKEN" |> Option.orElse (env.Env "GH_TOKEN") with
            | Some t when t <> "" -> [ "Authorization", "Bearer " + t ]
            | _ -> []
        let transport =
            { Release =
                fun r ->
                    let api = o.ApiBase.TrimEnd '/'
                    let url =
                        match r.Pin with
                        | Some tag -> $"{api}/repos/{r.Owner}/{r.Repo}/releases/tags/{Uri.EscapeDataString tag}"
                        | None -> $"{api}/repos/{r.Owner}/{r.Repo}/releases/latest"
                    o.Get url (("Accept", "application/vnd.github+json") :: auth r.Env)
                    |> Result.bind (fun body -> releaseOf "tag_name" (Text.Encoding.UTF8.GetString body))
              Download = fun r _ asset -> o.Get asset.Url (("Accept", "application/octet-stream") :: auth r.Env) }
        assemble
            { Id = "github"
              Label = "GitHub release"
              Prefix = prefix
              Safe = fun _ -> true
              Arch = o.Arch
              WriteBytes = o.WriteBytes
              Transport = transport }

    /// `GitHub.installer GitHub.defaults`.
    let github : Installer = installer defaults
