namespace Demo.Cli

open System.Text
open Flap
open Flap.Console
open Demo.Domain

/// The `PluginInstaller` port on top of Flap's plugin manager: installing runs `flap-demo plugin install` itself
/// (`Plugins.runWith`), so setup takes exactly the path a user's `plugin install` does, through the same
/// `PluginEnv` (a fake one in the tests).
module PluginManager =

    /// The arguments of the `plugin install` that installs `p`.
    let installArgs (p: DefaultPlugin) (force: bool) : string list =
        [ "plugin"; "install"; p.Source; "--name"; p.Name ]
        @ (match p.Pin with Some pin -> [ "--pin"; pin ] | None -> [])
        @ (if force then [ "--force" ] else [])

    // What `plugin install` printed on stderr, as one reason: its `error:` lines without the label.
    let private reasonOf (code: int) (err: string) : string =
        let lines =
            (Width.stripAnsi err).Split('\n')
            |> Array.map (fun l -> l.Trim())
            |> Array.filter (fun l -> l.StartsWith "error:")
            |> Array.map (fun l -> l.Substring("error:".Length).Trim())
        if lines.Length = 0 then "plugin install failed with exit code " + string code else String.concat "; " lines

    /// The installer for the host `app` with these plugin options. `suspend` wraps the processes an installer runs
    /// with its output shown (`dotnet tool update`), so they do not draw over a progress block.
    let installer (env: PluginEnv) (options: PluginHostOptions) (app: unit -> App) (suspend: (unit -> int) -> int) : PluginInstaller =
        let quietEnv = { env with Exec = fun path args vars -> suspend (fun () -> env.Exec path args vars) }
        { Installed = fun () -> Plugins.readIndex env options |> List.map (fun e -> e.Name)
          Install =
            fun p force ->
                let out = StringBuilder()
                let err = StringBuilder()
                let io: RunIo =
                    { Env = env.Env
                      Out = fun s -> out.Append s |> ignore
                      Err = fun s -> err.Append s |> ignore
                      OutTty = false
                      ErrTty = false
                      OnInterrupt = fun _ -> ignore
                      Exit = ignore }
                match Plugins.runWith quietEnv io (installArgs p force) (app ()) with
                | 0 -> Ok()
                | code -> Error(reasonOf code (err.ToString())) }
