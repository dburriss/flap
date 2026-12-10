namespace Flap.Plugins.Dotnet

open System
open System.Diagnostics
open System.IO
open System.Runtime.InteropServices
open Flap

/// Installing a plugin from a GitHub release with the `gh` CLI: `app plugin install ghcli:owner/app-foo`. The same
/// releases and assets as `GitHub`, but `gh` does the talking, so its login, its host (`GH_HOST`) and its rate limit
/// apply: prefer it for private repositories, GitHub Enterprise, or when `gh` is logged in already.
module GitHubCli =

    /// What a `gh` run said.
    type Ran =
        { ExitCode: int
          Stdout: string
          Stderr: string }

    /// What the installer needs from the outside, so a test replaces it. See `GitHubCli.defaults`.
    type Options =
        { /// The program: `gh`, or the full path of one.
          Gh: string
          /// The CPU the plugin must run on; it picks the release asset.
          Arch: Architecture
          /// `Run program args`: run it with these separate arguments and wait. `Error` when it cannot be started
          /// (it is not installed); a run that fails is an `Ok` with its exit code. May block.
          Run: string -> string list -> Result<Ran, string>
          /// Write a file; may raise.
          WriteBytes: string -> byte[] -> unit }

    let private timeout = TimeSpan.FromMinutes 5.0

    // Stdin closed (gh must not ask anything), stdout and stderr read, killed after `timeout`. The environment is
    // the process's own: `GH_HOST`, `GH_TOKEN` and the rest are `gh`'s to read, not ours.
    let private run (program: string) (args: string list) : Result<Ran, string> =
        try
            let psi = ProcessStartInfo(program)
            for a in args do
                psi.ArgumentList.Add a
            psi.UseShellExecute <- false
            psi.RedirectStandardInput <- true
            psi.RedirectStandardOutput <- true
            psi.RedirectStandardError <- true
            use p = Process.Start psi
            p.StandardInput.Close()
            let out = p.StandardOutput.ReadToEndAsync()
            let err = p.StandardError.ReadToEndAsync()
            if p.WaitForExit(int timeout.TotalMilliseconds) then
                p.WaitForExit()
                Ok { ExitCode = p.ExitCode; Stdout = out.Result; Stderr = err.Result }
            else
                (try p.Kill true with _ -> ())
                Ok { ExitCode = -1; Stdout = ""; Stderr = $"no answer within {int timeout.TotalMinutes} minutes" }
        with ex ->
            Error ex.Message

    /// The `gh` on the PATH, this machine's CPU, files on disk.
    let defaults : Options =
        { Gh = "gh"
          Arch = RuntimeInformation.OSArchitecture
          Run = run
          WriteBytes = fun path bytes -> File.WriteAllBytes(path, bytes) }

    let private prefix = "ghcli:"

    let private needed (o: Options) (why: string) =
        $"the gh CLI is needed: https://cli.github.com (could not run '{o.Gh}': {why})"

    // `gh <args>`: its stdout, or why not: it is not there, or its exit code and what it said on stderr (a login
    // that is missing is gh's own message: `gh auth login`).
    let private runGh (o: Options) (what: string) (args: string list) : Result<string, string> =
        match (try o.Run o.Gh args with ex -> Error ex.Message) with
        | Error why -> Error(needed o why)
        | Ok r when r.ExitCode = 0 -> Ok r.Stdout
        | Ok r ->
            let said = r.Stderr.Trim()
            Error($"'gh {what}' failed with exit code {r.ExitCode}" + (if said = "" then "" else ": " + said))

    let private repoOf (r: GitHub.Ref) = $"{r.Owner}/{r.Repo}"

    // Downloaded into a folder of its own, read back and removed again, whatever happens.
    let private download (o: Options) (r: GitHub.Ref) (release: GitHub.Release) (asset: GitHub.Asset) : Result<byte[], string> =
        match release.Tag |> Option.orElse r.Pin with
        | None -> Error "the release has no tag to download from"
        | Some _ when Path.GetFileName asset.Name <> asset.Name -> Error $"'{asset.Name}' is not a file name"
        | Some tag ->
            let dir = Directory.CreateTempSubdirectory("flap-gh-").FullName
            try
                try
                    runGh o "release download" [ "release"; "download"; tag; "--repo"; repoOf r; "--pattern"; asset.Name; "--dir"; dir; "--clobber" ]
                    |> Result.bind (fun _ ->
                        let file = Path.Combine(dir, asset.Name)
                        if File.Exists file then Ok(File.ReadAllBytes file) else Error $"gh downloaded no file '{asset.Name}'")
                with ex ->
                    Error ex.Message
            finally
                try Directory.Delete(dir, true) with _ -> ()

    /// The installer for `ghcli:owner/repo`: like `GitHub.installer`, but the release is read with
    /// `gh release view` and the asset downloaded with `gh release download`, so `gh`'s login, host (`GH_HOST`) and
    /// rate limit apply, and private repositories and GitHub Enterprise work as they do for `gh`. No token is read
    /// or sent here. The release tag (or `--pin`) is the plugin's version; `upgrade` installs the latest release
    /// again unless the plugin was installed with `--pin`. List it before `Installer.localFile` in
    /// `PluginHostOptions.installers`, next to `GitHub.github` if a host wants both.
    let installer (o: Options) : Installer =
        let transport : GitHub.Transport =
            { Release =
                fun r ->
                    runGh o "release view" ([ "release"; "view" ] @ Option.toList r.Pin @ [ "--repo"; repoOf r; "--json"; "tagName,assets" ])
                    |> Result.bind (GitHub.releaseOf "tagName")
              Download = download o }
        GitHub.assemble
            { Id = "gh"
              Label = "GitHub release (gh CLI)"
              Prefix = prefix
              Safe = NuGet.safe
              Arch = o.Arch
              WriteBytes = o.WriteBytes
              Transport = transport }

    /// `GitHubCli.installer GitHubCli.defaults`.
    let gh : Installer = installer defaults
