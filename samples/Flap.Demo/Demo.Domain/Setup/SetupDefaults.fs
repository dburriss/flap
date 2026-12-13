namespace Demo.Domain

/// A port: the host's plugin manager.
type PluginInstaller =
    { /// The names of the plugins installed now.
      Installed: unit -> string list
      /// Install one plugin (replacing it when `force`); `Error` says why it could not.
      Install: DefaultPlugin -> bool -> Result<unit, string> }

/// A port: how setup shows what it is doing (a spinner per plugin and a bar across them, or plain lines).
type SetupProgress =
    { Begin: DefaultPlugin list -> unit
      Installing: DefaultPlugin -> unit
      Installed: DefaultPlugin -> unit
      Skipped: DefaultPlugin -> unit
      Failed: DefaultPlugin -> string -> unit
      End: unit -> unit }

/// Slice: install the default plugins that are missing.
module SetupDefaults =

    type Command =
        { Plugins: DefaultPlugin list
          /// Install again even when installed.
          Force: bool }

    type Outcome =
        | Installed
        | AlreadyInstalled
        | Failed of reason: string

    /// The plugins of `plugins` that are not installed.
    let missing (installer: PluginInstaller) (plugins: DefaultPlugin list) : DefaultPlugin list =
        let installed = installer.Installed()
        plugins |> List.filter (fun p -> not (List.contains p.Name installed))

    /// Install each plugin in turn (a failure does not stop the others) and say how each went.
    let handle (installer: PluginInstaller) (progress: SetupProgress) (cmd: Command) : (DefaultPlugin * Outcome) list =
        let installed = installer.Installed()
        progress.Begin cmd.Plugins
        try
            cmd.Plugins
            |> List.map (fun p ->
                if not cmd.Force && List.contains p.Name installed then
                    progress.Skipped p
                    p, AlreadyInstalled
                else
                    progress.Installing p
                    let outcome =
                        try
                            installer.Install p cmd.Force
                        with ex ->
                            Error ex.Message
                    match outcome with
                    | Ok() ->
                        progress.Installed p
                        p, Installed
                    | Error reason ->
                        progress.Failed p reason
                        p, Failed reason)
        finally
            progress.End()
