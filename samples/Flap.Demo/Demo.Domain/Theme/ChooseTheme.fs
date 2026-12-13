namespace Demo.Domain

/// Slice: choose the theme, and say which one is chosen. The known names come from the host (they are the
/// console library's named themes), so the domain does not depend on it.
module ChooseTheme =

    /// The theme a run uses when none was chosen.
    [<Literal>]
    let Fallback = "default"

    type Command = { Name: string; Known: string list }

    /// The chosen theme, or `Fallback`.
    let current (store: SettingsStore) : string = store.Load().Theme |> Option.defaultValue Fallback

    /// Remember `cmd.Name` (matched case-insensitively against the known names) and return its canonical name.
    let handle (store: SettingsStore) (cmd: Command) : Result<string, DomainError> =
        let wanted = cmd.Name.Trim().ToLowerInvariant()
        match cmd.Known |> List.tryFind (fun k -> k.ToLowerInvariant() = wanted) with
        | None -> Error(UnknownTheme(cmd.Name, cmd.Known))
        | Some name ->
            match store.Save { store.Load() with Theme = Some name } with
            | Ok() -> Ok name
            | Error reason -> Error(SaveFailed reason)
