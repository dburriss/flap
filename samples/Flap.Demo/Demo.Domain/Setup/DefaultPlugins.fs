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

    /// The release of each plugin. Every package of the repository is tagged on its own (`flap-demo-prompts-v0.1.0`),
    /// so a GitHub source is pinned to its tag: "the latest release" of the repository could be another package's.
    [<Literal>]
    let Version = "0.1.0"

    /// A .NET tool on NuGet, installed with `dotnet tool` (`ToolCommandName flap-demo-tui`).
    let tui: DefaultPlugin =
        { Name = "tui"
          Source = "nuget:Flap.Demo.Tui"
          Pin = None
          About = "a full-screen terminal UI" }

    /// Release assets of this repository, downloaded over HTTPS.
    let prompts: DefaultPlugin =
        { Name = "prompts"
          Source = "gh:" + Repository
          Pin = Some("flap-demo-prompts-v" + Version)
          About = "line-mode questions and answers" }

    /// Release assets of this repository, downloaded with the `gh` CLI.
    let ops: DefaultPlugin =
        { Name = "ops"
          Source = "ghcli:" + Repository
          Pin = Some("flap-demo-ops-v" + Version)
          About = "progress bars, spinners and structured output" }

    let all: DefaultPlugin list = [ tui; prompts; ops ]

    let names: string list = all |> List.map (fun p -> p.Name)
