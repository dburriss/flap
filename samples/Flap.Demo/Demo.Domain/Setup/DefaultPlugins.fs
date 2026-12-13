namespace Demo.Domain

/// A plugin the demo installs by default.
type DefaultPlugin =
    { /// The name it runs under: `flap-demo <name>`.
      Name: string
      /// What `flap-demo plugin install` is given.
      Source: string
      /// The release tag or package version to install (`--pin`); `None` for the latest.
      Pin: string option
      About: string }

/// The default plugins, and where they come from: the one place that names packages, repositories and tags.
module DefaultPlugins =

    /// The GitHub repository the plugins are released from (`git remote -v`).
    [<Literal>]
    let Repository = "dburriss/flap"

    /// The version of the whole demo set: the host, `tui` on NuGet and the `prompts` and `ops` binaries released
    /// together as the GitHub release `flap-demo-v<Version>`. It is `<Version>` in `samples/Flap.Demo/Version.props`:
    /// `./publish.sh demo` rewrites it on a release and a test (`Flap.Demo.Tests`) fails when they differ. The host's
    /// `Host.Version` is this constant.
    [<Literal>]
    let Version = "0.1.0-beta1"

    /// The tag of the release: every package of the repository is tagged on its own, so a GitHub source is pinned to
    /// its tag ("the latest release" of the repository could be another package's). A NuGet source is pinned to the
    /// same version, because a package with only prerelease versions cannot be installed without one.
    [<Literal>]
    let Tag = "flap-demo-v" + Version

    /// A .NET tool on NuGet, installed with `dotnet tool` (`ToolCommandName flap-demo-tui`).
    let tui: DefaultPlugin =
        { Name = "tui"
          Source = "nuget:Flap.Demo.Tui"
          Pin = Some Version
          About = "a full-screen terminal UI" }

    /// Release assets of this repository, downloaded over HTTPS.
    let prompts: DefaultPlugin =
        { Name = "prompts"
          Source = "gh:" + Repository
          Pin = Some Tag
          About = "line-mode questions and answers" }

    /// Release assets of this repository, downloaded with the `gh` CLI.
    let ops: DefaultPlugin =
        { Name = "ops"
          Source = "ghcli:" + Repository
          Pin = Some Tag
          About = "progress bars, spinners and structured output" }

    let all: DefaultPlugin list = [ tui; prompts; ops ]

    let names: string list = all |> List.map (fun p -> p.Name)
