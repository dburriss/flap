namespace Demo.Domain

open System

/// The formats `view` understands. To add one, add a case here, an extension in `ViewDocument.byExtension`, and
/// its renderer in the CLI's `ViewCli.render`.
type Format =
    | Json
    | Yaml
    | Markdown

/// Slice: read a document and decide how to show it.
module ViewDocument =

    type Source =
        | File of path: string
        | Stdin

    type Command =
        { Source: Source
          /// `--format`; `None` decides from the extension (or, for stdin, the first character).
          Format: Format option }

    type Document = { Format: Format; Text: string }

    let private extensions = [ ".json", Json; ".yaml", Yaml; ".yml", Yaml; ".md", Markdown; ".markdown", Markdown ]

    /// The format a file name says, from its extension.
    let byExtension (path: string) : Format option =
        let lower = path.ToLowerInvariant()
        extensions |> List.tryFind (fun (ext, _) -> lower.EndsWith(ext, StringComparison.Ordinal)) |> Option.map snd

    /// The format of text with no name: JSON when it starts with `{` or `[`, else YAML (which is the looser of
    /// the two). Markdown is never guessed (a `#` line is a heading in one and a comment in the other), so stdin
    /// needs `--format markdown`.
    let sniff (text: string) : Format =
        let t = text.TrimStart()
        if t.StartsWith "{" || t.StartsWith "[" then Json else Yaml

    let private describe (source: Source) =
        match source with
        | File path -> path
        | Stdin -> "stdin"

    let handle (docs: Documents) (cmd: Command) : Result<Document, DomainError> =
        let read =
            match cmd.Source with
            | File path -> docs.Read path
            | Stdin -> docs.ReadStdin()
        match read with
        | Error reason -> Error(Unreadable(describe cmd.Source, reason))
        | Ok text ->
            let format =
                match cmd.Format, cmd.Source with
                | Some f, _ -> Ok f
                | None, Stdin -> Ok(sniff text)
                | None, File path ->
                    match byExtension path with
                    | Some f -> Ok f
                    | None -> Error(UnknownFormat path)
            format |> Result.map (fun f -> { Format = f; Text = text })
