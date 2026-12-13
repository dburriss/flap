namespace Demo.Domain

/// What the demo remembers between runs.
type Settings =
    { /// The name of the chosen theme; `None` until one is chosen.
      Theme: string option }

module Settings =

    let empty: Settings = { Theme = None }

type DomainError =
    | UnknownTheme of name: string * known: string list
    | UnknownFormat of source: string
    | Unreadable of source: string * reason: string
    | SaveFailed of reason: string

/// A port: where settings are kept. The host (the CLI) supplies it.
type SettingsStore =
    { Load: unit -> Settings
      Save: Settings -> Result<unit, string> }

/// A port: where documents are read from.
type Documents =
    { Read: string -> Result<string, string>
      ReadStdin: unit -> Result<string, string> }
