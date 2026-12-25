namespace Flap.Cli

open Flap
open Flap.Console

/// The global options as a handler reads them (`Env.flags`).
type Flags =
    { /// `--theme NAME` (already checked against `Theme.names` by the parser).
      Theme: string option
      /// `--no-color`.
      NoColor: bool
      /// `--ascii`.
      Ascii: bool
      /// `--width N`.
      Width: int option
      /// `--non-interactive` or `FLAP_NON_INTERACTIVE` (the parser reads the variable), or `non-interactive: true`
      /// in a config file.
      NonInteractive: bool
      /// What the config files set (`Settings.empty` without any). The command line and the environment win.
      Settings: Settings }

/// What a handler draws with, built once per run by `Env.ofContext`.
type Screen =
    { /// stdout, for the result and for display commands (tables, panels). Its colour level is `NoColour` (and its
      /// theme `Theme.plain`) unless stdout is a coloured terminal, so piped output is clean.
      Out: Terminal
      /// stderr, for prompts, spinners and bars, so stdout carries only the result.
      Err: Terminal
      /// Prompts: drawn on `Err`, keys from `Ports.Keys`, `NonInteractive.UseDefault`; with `--non-interactive` or
      /// `CI` they take their default even at a terminal. A command may change the policy
      /// (`Ask.withNonInteractive`).
      Prompt: PromptEnv
      /// Nobody can answer a prompt: `--non-interactive`, `FLAP_NON_INTERACTIVE`, `CI`, or no terminal to read keys
      /// from or to draw on.
      NonInteractive: bool }

/// Builds a handler's `Screen` from the global options, the environment and the terminals. Everything but
/// `ofContext` takes the `Flags` and `Ports` as values and is pure, so each rule is tested directly.
module Env =

    /// The settings of the config files: none when there are none, or when they could not be read (that is
    /// reported, and the run ended, before any handler: see `Cli`).
    let settings (ports: Ports) : Settings =
        match ports.Config() with
        | Ok loaded -> loaded.Settings
        | Error _ -> Settings.empty

    /// The global options of this run: the command line (and the variables the parser reads), then the config
    /// files for what the command line leaves out.
    let flags (ports: Ports) (ctx: Context) : Flags =
        let file = settings ports
        { Theme = Context.tryString Global.Option.theme ctx
          NoColor = Context.flag Global.Option.noColor ctx
          Ascii = Context.flag Global.Option.ascii ctx || file.Ascii = Some true
          Width =
            Context.tryString Global.Option.width ctx
            |> Option.bind (fun w ->
                match System.Int32.TryParse w with
                | true, n when n > 0 -> Some n
                | _ -> None)
            |> Option.orElse file.Width
          NonInteractive = Context.flag Global.Option.nonInteractive ctx || file.NonInteractive = Some true
          Settings = file }

    /// The theme: `--theme`, else `FLAP_THEME` (an unknown name is ignored), else a config file's `theme`, else
    /// `Theme.defaultTheme`. Not yet downgraded to a colour level.
    let theme (ports: Ports) (flags: Flags) : Theme =
        flags.Theme
        |> Option.bind Theme.tryFind
        |> Option.orElseWith (fun () -> ports.Env Global.Variable.theme |> Option.bind Theme.tryFind)
        |> Option.orElseWith (fun () -> flags.Settings.Theme |> Option.bind Theme.tryFind)
        |> Option.defaultValue Theme.defaultTheme

    /// The colour level of a stream: `NoColour` with `--no-color`, otherwise `Capability.colourLevel` (`NO_COLOR`,
    /// `FORCE_COLOR`, `CLICOLOR`, `TERM=dumb`, whether the stream is a terminal, and the level it advertises).
    /// A config file's `color: false` counts like `NO_COLOR`, below the variables: `FORCE_COLOR` still wins over it.
    let colourLevel (ports: Ports) (flags: Flags) (isTty: bool) : ColourLevel =
        let fileOff = flags.Settings.Color = Some false && (ports.Env "FORCE_COLOR").IsNone
        if flags.NoColor || fileOff then NoColour else Capability.colourLevel ports.Env isTty

    /// The glyphs: ASCII with `--ascii`, otherwise `Capability.glyphSet` (`TERM`, the locale, Windows).
    let glyphs (ports: Ports) (flags: Flags) : GlyphSet =
        if flags.Ascii then GlyphSet.Ascii else Capability.glyphSet ports.Env ports.IsWindows

    /// The width in columns: `--width`, otherwise the terminal's.
    let width (ports: Ports) (flags: Flags) : int =
        match flags.Width with
        | Some w -> w
        | None -> ports.Width()

    /// Whether this run is CI, or `--non-interactive` / `FLAP_NON_INTERACTIVE` was given: prompts must not wait
    /// even at a terminal.
    let private forced (ports: Ports) (flags: Flags) : bool = flags.NonInteractive || Ask.isCi ports.Env

    /// Whether nobody can answer a prompt: `--non-interactive` / `FLAP_NON_INTERACTIVE`, `CI`, no terminal to read
    /// keys from, or no terminal on stderr to draw the prompt on (`TERM=dumb` counts as none). Data piped into stdin
    /// alone does not count: keys come from `Ports.Keys`.
    let nonInteractive (ports: Ports) (flags: Flags) : bool =
        forced ports flags
        || not ports.Keys.IsInputTty
        || not (Capability.supportsAnimation ports.ErrTty (ports.Env "TERM"))

    /// A terminal that writes with `write`, for a stream that is (or is not) a terminal.
    let terminal (ports: Ports) (flags: Flags) (write: string -> unit) (isTty: bool) : Terminal =
        let level = colourLevel ports flags isTty
        let resize =
            match flags.Width with
            | Some _ -> Terminal.noResize
            | None -> ports.OnResize
        { Write = write
          Width = (fun () -> width ports flags)
          Height = ports.Height
          OnResize = resize
          IsTty = Capability.supportsAnimation isTty (ports.Env "TERM")
          SupportsColour = level <> NoColour
          ColourLevel = level
          Links = Capability.supportsLinks ports.Env isTty level
          Glyphs = glyphs ports flags
          Theme = Theme.downgrade level (theme ports flags) }

    /// The screen of a run that writes stdout with `out` and stderr with `err`.
    let screen (ports: Ports) (flags: Flags) (out: string -> unit) (err: string -> unit) : Screen =
        let errTerm = terminal ports flags err ports.ErrTty
        { Out = terminal ports flags out ports.OutTty
          Err = errTerm
          Prompt =
            { Output = errTerm
              Input = ports.Keys
              NonInteractive = NonInteractive.UseDefault
              IsCi = forced ports flags }
          NonInteractive = nonInteractive ports flags }

    /// The screen a handler draws with: its global options, and `ctx.Out` / `ctx.Err` for the streams.
    let ofContext (ports: Ports) (ctx: Context) : Screen = screen ports (flags ports ctx) ctx.Out ctx.Err
