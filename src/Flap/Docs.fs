namespace Flap

open System
open System.Text
open Flexi.Json

/// Options for `Docs.man` and `Docs.manPages`. Nothing is read from the clock or the environment: the date is
/// an input, so the same command tree always gives the same page.
type ManOptions =
    { /// The manual section: 1 = user commands.
      Section: int
      /// The date in the page header, e.g. `2026-12-04`.
      Date: string
      /// The manual's name in the page footer (default `User Commands`).
      Manual: string
      /// The product in the page footer. `None` = the command name and its version.
      Source: string option
      /// Include hidden args, commands and possible values.
      IncludeHidden: bool }

module ManOptions =
    /// Section 1, manual `User Commands`, hidden items left out. `date` goes in the page header.
    let create (date: string) : ManOptions =
        { Section = 1; Date = date; Manual = "User Commands"; Source = None; IncludeHidden = false }
    let section (n: int) (o: ManOptions) = { o with Section = n }
    let manual (m: string) (o: ManOptions) = { o with Manual = m }
    let source (s: string) (o: ManOptions) = { o with Source = Some s }
    let includeHidden (o: ManOptions) = { o with IncludeHidden = true }

/// Options for `Docs.markdown` and `Docs.markdownFiles`.
type MarkdownOptions =
    { /// The document's top heading. `None` = `<name> reference` (so it never has the anchor of the root command).
      Title: string option
      /// Include hidden args, commands and possible values.
      IncludeHidden: bool }

module MarkdownOptions =
    let create : MarkdownOptions = { Title = None; IncludeHidden = false }
    let title (t: string) (o: MarkdownOptions) = { o with Title = Some t }
    let includeHidden (o: MarkdownOptions) = { o with IncludeHidden = true }

/// Options for `Docs.spec`.
type SpecOptions =
    { /// Include hidden args, commands and possible values (marked `"hidden": true`).
      IncludeHidden: bool }

module SpecOptions =
    let create : SpecOptions = { IncludeHidden = false }
    let includeHidden (o: SpecOptions) = { o with IncludeHidden = true }

/// Documentation generated from a `Command` tree: man pages, Markdown and a JSON spec. Like
/// `Completions.generate`, every function is pure (a command and options in, text or `(path, content)` pairs
/// out): writing files is the caller's job.
module Docs =

    open DocModel

    // ---------------------------------------------------------------- roff

    module private Roff =
        /// A line that starts with `.` or `'` would be read as a macro.
        let private fix (l: string) =
            if l.StartsWith(".", StringComparison.Ordinal) || l.StartsWith("'", StringComparison.Ordinal) then
                "\\&" + l
            else
                l

        /// Prose: backslashes and leading `.` / `'` escaped.
        let text (s: string) : string =
            s.Replace("\r\n", "\n").Replace("\\", "\\e").Split('\n') |> Array.map fix |> String.concat "\n"

        /// Names (options, commands, examples): like `text`, with hyphens written as `\-` so they stay minus signs.
        let name (s: string) : string = (text s).Replace("-", "\\-")

        /// A macro argument that is already escaped.
        let quoted (escaped: string) : string = "\"" + escaped.Replace("\"", "\\(dq") + "\""

        let bold (s: string) = "\\fB" + name s + "\\fR"
        let italic (s: string) = "\\fI" + name s + "\\fR"

        let segs (ss: LabelPart list) : string =
            ss
            |> List.map (fun s ->
                match s with
                | LabelPart.Text t -> text t
                | LabelPart.Name t -> bold t
                | LabelPart.Value t -> italic t)
            |> String.concat ""

        /// The usage line: the command path in bold, `<PLACEHOLDERS>` in italics and options in bold.
        let usage (path: string) (u: string) : string =
            let rest = u.Substring path.Length
            let sb = StringBuilder(bold path)
            let n = rest.Length
            let mutable i = 0
            while i < n do
                let c = rest.[i]
                if String.CompareOrdinal(rest, i, "[OPTIONS]", 0, 9) = 0 then
                    sb.Append("[").Append(italic "OPTIONS").Append("]") |> ignore
                    i <- i + 9
                elif c = '<' && i + 1 < n && rest.[i + 1] <> '-' then
                    let j = rest.IndexOf('>', i)
                    let j = if j < 0 then n - 1 else j
                    sb.Append("<").Append(italic (rest.Substring(i + 1, j - i - 1))).Append(">") |> ignore
                    i <- j + 1
                elif c = '-' && (i = 0 || " <|[".IndexOf rest.[i - 1] >= 0) then
                    let mutable j = i
                    while j < n && " =<>|]".IndexOf rest.[j] < 0 do
                        j <- j + 1
                    sb.Append(bold (rest.Substring(i, j - i))) |> ignore
                    i <- j
                else
                    sb.Append(if c = '\\' then "\\e" elif c = '-' then "\\-" else string c) |> ignore
                    i <- i + 1
            sb.ToString()

    let private intersperse (sep: string) (xs: string list) : string list =
        xs |> List.mapi (fun i x -> if i = 0 then [ x ] else [ sep; x ]) |> List.concat

    /// Paragraphs of prose separated by `sep` (`.PP` between sections, `.sp` inside an indented body).
    let private prose (sep: string) (paras: string list) : string list =
        paras |> List.map Roff.text |> intersperse sep

    let private valueEntries (a: HelpArg) : string list =
        if (values a).IsEmpty then
            []
        else
            let entry (v: PossibleValue) =
                let extra =
                    (if v.Aliases.IsEmpty then "" else " [aliases: " + String.concat ", " v.Aliases + "]")
                    + (if v.Hidden then " (hidden)" else "")
                [ ".TP"; Roff.bold v.Name; Roff.text (defaultArg v.Help "" + extra) ]
            ".RS" :: (values a |> List.collect entry) @ [ ".RE" ]

    /// One option or argument as a `.TP` entry; the bracketed notes end its last paragraph.
    let private argEntry (a: HelpArg) : string list =
        let paras = a.Paragraphs |> List.map Roff.text
        let paras =
            match noteText a |> Option.map Roff.text, List.rev paras with
            | None, _ -> paras
            | Some n, [] -> [ n ]
            | Some n, last :: before -> List.rev ((last + " " + n) :: before)
        ".TP" :: Roff.segs a.Label :: intersperse ".sp" paras @ valueEntries a

    /// A section of entries; args with a help heading go under `.SS` of their own.
    let private argSection (title: string) (xs: HelpArg list) : string list =
        if xs.IsEmpty then
            []
        else
            let headings = xs |> List.choose (fun a -> a.Arg.HelpHeading) |> List.distinct
            (".SH " + title)
            :: (xs |> List.filter (fun a -> a.Arg.HelpHeading.IsNone) |> List.collect argEntry)
            @ (headings
               |> List.collect (fun h ->
                   (".SS " + Roff.quoted (Roff.text h))
                   :: (xs |> List.filter (fun a -> a.Arg.HelpHeading = Some h) |> List.collect argEntry)))

    /// Examples: each is an optional description and an indented, unfilled command line. `head` opens the
    /// section; without one (`None`) the first description starts with a `.PP` because entries precede it.
    let private examples (head: string option) (ex: (string * string) list) : string list =
        if ex.IsEmpty then
            []
        else
            let entry (i: int) (line: string, desc: string) =
                (if desc = "" then (if i = 0 && head.IsNone then [ ".PP" ] else [])
                 else (if i = 0 && head.IsSome then [] else [ ".PP" ]) @ [ Roff.text desc ])
                @ [ ".RS 4"; ".nf"; Roff.name line; ".fi"; ".RE" ]
            Option.toList head @ (ex |> List.mapi entry |> List.concat)

    let private exitStatus : string list =
        [ ".SH EXIT STATUS"
          ".TP"
          Roff.bold "0"
          "Success. Also the status of \\-\\-help and \\-\\-version."
          ".TP"
          Roff.bold "2"
          "Usage error: an unknown, invalid or missing argument." ]

    /// `(variable, arg)` pairs, one per variable.
    let private envOf (nodes: DocNode list) : (string * HelpArg) list =
        nodes
        |> List.collect (fun n -> allArgs n |> List.choose (fun a -> a.Env |> Option.map (fun e -> e, a)))
        |> List.distinctBy fst

    let private environment (nodes: DocNode list) : string list =
        match envOf nodes with
        | [] -> []
        | vars ->
            ".SH ENVIRONMENT"
            :: (vars
                |> List.collect (fun (e, a) ->
                    [ ".TP"; Roff.bold e; "Used for " + Roff.bold (Help.argDisplay a.Arg) + " when it is not given." ]))

    let private versionSection (root: DocNode) : string list =
        match root.Cmd.VersionText with
        | Some v -> [ ".SH VERSION"; Roff.text v ]
        | None -> []

    let private authorSection (root: DocNode) : string list =
        match root.Cmd.Author with
        | Some a -> [ ".SH AUTHOR"; Roff.text a ]
        | None -> []

    let private header (o: ManOptions) (root: DocNode) (n: DocNode) : string list =
        let source =
            match o.Source with
            | Some s -> s
            | None ->
                match root.Cmd.VersionText with
                | Some v -> root.Cmd.Name + " " + v
                | None -> root.Cmd.Name
        [ ".TH "
          + Roff.quoted ((stem n |> Roff.name).ToUpperInvariant())
          + " "
          + string o.Section
          + " "
          + Roff.quoted (Roff.text o.Date)
          + " "
          + Roff.quoted (Roff.text source)
          + " "
          + Roff.quoted (Roff.text o.Manual) ]

    let private nameSection (n: DocNode) : string list =
        [ ".SH NAME"
          Roff.name (stem n) + (match n.Cmd.About with Some a -> " \\- " + Roff.text (a.Replace("\n", " ")) | None -> "") ]

    let private synopsis (n: DocNode) : string list =
        [ ".SH SYNOPSIS"; Roff.usage (String.concat " " n.Path) n.Usage ]

    let private description (n: DocNode) : string list =
        // The about alone is already in NAME.
        let aboutOnly = n.Description = (n.Cmd.About |> Option.map Help.paragraphs |> Option.defaultValue [])
        if n.Description.IsEmpty || aboutOnly then [] else ".SH DESCRIPTION" :: prose ".PP" n.Description

    let private aliasNote (n: DocNode) =
        if n.Cmd.CommandAliases.IsEmpty then "" else " [aliases: " + String.concat ", " n.Cmd.CommandAliases + "]"

    let private pageName (o: ManOptions) (n: DocNode) : string = stem n + "." + string o.Section

    let private pageOf (o: ManOptions) (root: DocNode) (parent: DocNode option) (n: DocNode) : string =
        let ref (x: DocNode) = Roff.bold (stem x) + "(" + string o.Section + ")"
        let subs =
            if n.Subs.IsEmpty then
                []
            else
                ".SH SUBCOMMANDS"
                :: (n.Subs
                    |> List.collect (fun s ->
                        [ ".TP"; ref s; Roff.text (defaultArg s.Cmd.About "" + aliasNote s + (if s.Cmd.HiddenCommand then " [hidden]" else "")) ]))
        let seeAlso =
            match (parent |> Option.toList) @ n.Subs with
            | [] -> []
            | xs -> [ ".SH SEE ALSO"; xs |> List.map ref |> String.concat ", " ]
        [ header o root n
          nameSection n
          synopsis n
          description n
          argSection "ARGUMENTS" n.Positionals
          argSection "OPTIONS" n.Options
          argSection "GLOBAL OPTIONS" n.Inherited
          subs
          examples (Some ".SH EXAMPLES") n.Cmd.Examples
          environment [ n ]
          exitStatus
          versionSection (if parent.IsNone then n else root)
          authorSection (if parent.IsNone then n else root)
          seeAlso ]
        |> List.concat
        |> String.concat "\n"
        |> fun s -> s + "\n"

    /// One man page per command, as `(file name, content)`: `app.1`, `app-remote.1`, `app-remote-add.1`. Each
    /// page has NAME, SYNOPSIS (the usage line), DESCRIPTION, ARGUMENTS, OPTIONS, GLOBAL OPTIONS, SUBCOMMANDS,
    /// EXAMPLES, ENVIRONMENT, EXIT STATUS, VERSION, AUTHOR and SEE ALSO (the parent and the subcommands).
    /// Write them with the file names given and install them under `man1/`.
    let manPages (o: ManOptions) (app: App) : (string * string) list =
        let root = DocModel.build (Defaults.messagesOf app.Options) o.IncludeHidden app.Command
        let rec go (parent: DocNode option) (n: DocNode) =
            (pageName o n, pageOf o root parent n) :: (n.Subs |> List.collect (go (Some n)))
        go None root

    /// The whole command tree in one page: the root command's sections, then a COMMANDS section with a
    /// subsection for every subcommand (usage, description, options, examples), then ENVIRONMENT and EXIT STATUS.
    let man (o: ManOptions) (app: App) : string =
        let root = DocModel.build (Defaults.messagesOf app.Options) o.IncludeHidden app.Command
        let all = flatten root
        let block (n: DocNode) : string list =
            let paras =
                (match n.Cmd.About with
                 | Some a -> [ Roff.text a + aliasNote n ]
                 | None -> [])
                @ [ Roff.usage (String.concat " " n.Path) n.Usage ]
                @ (n.Description |> List.filter (fun d -> Some d <> n.Cmd.About) |> List.map Roff.text)
            (".SS " + Roff.quoted (Roff.name (String.concat " " n.Path)))
            :: intersperse ".PP" paras
            @ (n.Positionals @ n.Options |> List.collect argEntry)
            @ examples None n.Cmd.Examples
        let commands =
            match all with
            | _ :: (_ :: _ as rest) -> ".SH COMMANDS" :: (rest |> List.collect block)
            | _ -> []
        [ header o root root
          nameSection root
          synopsis root
          description root
          argSection "ARGUMENTS" root.Positionals
          argSection "OPTIONS" root.Options
          examples (Some ".SH EXAMPLES") root.Cmd.Examples
          commands
          environment all
          exitStatus
          versionSection root
          authorSection root ]
        |> List.concat
        |> String.concat "\n"
        |> fun s -> s + "\n"

    // ------------------------------------------------------------ Markdown

    module private Md =
        /// The first character of a line that would start a block (`#`, `-`, `+`, `1.`).
        let private blockStart (l: string) =
            l.Length > 0
            && (l.[0] = '#' || l.[0] = '-' || l.[0] = '+'
                || (Char.IsDigit l.[0] && (let t = l.TrimStart([| '0'; '1'; '2'; '3'; '4'; '5'; '6'; '7'; '8'; '9' |]) in t.StartsWith(".", StringComparison.Ordinal) || t.StartsWith(")", StringComparison.Ordinal))))

        /// Prose: Markdown punctuation is backslash-escaped, and a line that would start a heading or list is guarded.
        let text (s: string) : string =
            let sb = StringBuilder()
            for c in s.Replace("\r\n", "\n") do
                match c with
                | '\\' | '`' | '*' | '_' | '[' | ']' | '<' | '>' | '|' -> sb.Append('\\').Append(c) |> ignore
                | _ -> sb.Append c |> ignore
            sb.ToString().Split('\n')
            |> Array.map (fun l -> if blockStart l then "\\" + l else l)
            |> String.concat "\n"

        /// The longest run of `c` in `s`.
        let private longestRun (c: char) (s: string) : int =
            let mutable best = 0
            let mutable cur = 0
            for x in s do
                if x = c then
                    cur <- cur + 1
                    best <- max best cur
                else
                    cur <- 0
            best

        /// An inline code span, with a fence longer than any backtick run inside it.
        let code (s: string) : string =
            let s = s.Replace("\r", "").Replace("\n", " ")
            let fence = String.replicate (longestRun '`' s + 1) "`"
            let pad = if s = "" || s.StartsWith("`", StringComparison.Ordinal) || s.EndsWith("`", StringComparison.Ordinal) then " " else ""
            fence + pad + s + pad + fence

        /// A fenced code block that cannot be closed by its own content.
        let fenced (lines: string list) : string list =
            let fence = String.replicate (max 3 (longestRun '`' (String.concat "\n" lines) + 1)) "`"
            [ fence ] @ lines @ [ fence ]

        /// A code span for a table cell: `|` is escaped (prose already is, see `text`).
        let cellCode (s: string) : string = (code s).Replace("|", "\\|")

        /// A table cell: no newlines.
        let cell (s: string) : string = s.Replace("\r", "").Replace("\n", " ")

        /// The anchor GitHub gives a heading: lower case, spaces to hyphens, other punctuation dropped.
        let slug (s: string) : string =
            s.ToLowerInvariant()
            |> Seq.choose (fun c ->
                if Char.IsLetterOrDigit c || c = '-' || c = '_' then Some(string c)
                elif c = ' ' then Some "-"
                else None)
            |> String.concat ""

        let label (a: HelpArg) : string =
            LabelPart.plain a.Label

        let note (n: Note) : string =
            match n with
            | NRequired -> "*Required.*"
            | NHidden -> "*Hidden.*"
            | NDefault d -> "Default: " + code d + "."
            | NDefaultMissing d -> "Default when no value is given: " + code d + "."
            | NEnv e -> "Env: " + code e + "."
            | NConfig k -> "Config: " + code k + "."
            | NValues vs -> "Possible values: " + (vs |> List.map code |> String.concat ", ") + "."

        let indent (lines: string list) = lines |> List.map (fun l -> if l = "" then l else "  " + l)

        /// A list item: label, an em dash and the description; further paragraphs are indented under it, the
        /// notes end the last one, and described possible values are a nested list.
        let bullet (a: HelpArg) : string list =
            let paras = a.Paragraphs |> List.map text
            let notes = notes a |> List.map note |> String.concat " "
            let paras =
                match notes, List.rev paras with
                | "", _ -> paras
                | n, [] -> [ n ]
                | n, last :: before ->
                    // The notes are sentences: end the text before them with a full stop.
                    let stop = if ".!?:".IndexOf(last.[last.Length - 1]) >= 0 then "" else "."
                    List.rev ((last + stop + " " + n) :: before)
            let values =
                values a
                |> List.map (fun v ->
                    let extra =
                        (if v.Aliases.IsEmpty then "" else " (aliases: " + (v.Aliases |> List.map code |> String.concat ", ") + ")")
                        + (if v.Hidden then " *(hidden)*" else "")
                    "  - " + code v.Name + (match v.Help with Some h -> ": " + text (h.Replace("\n", " ")) | None -> "") + extra)
            let body =
                match paras with
                | [] -> [ "- " + code (label a) ]
                | first :: rest ->
                    let fl = first.Split('\n') |> List.ofArray
                    ("- " + code (label a) + " — " + List.head fl)
                    :: indent (List.tail fl)
                    @ (rest |> List.collect (fun p -> "" :: indent (p.Split('\n') |> List.ofArray)))
            body @ (if values.IsEmpty then [] else (if paras.Length > 1 then [ "" ] else []) @ values)

        /// A `**Title:**` list of args, with help headings as lists of their own.
        let argList (title: string) (xs: HelpArg list) : string list =
            if xs.IsEmpty then
                []
            else
                let plain = xs |> List.filter (fun a -> a.Arg.HelpHeading.IsNone)
                let headings = xs |> List.choose (fun a -> a.Arg.HelpHeading) |> List.distinct
                [ [ "**" + title + ":**"; "" ]
                  plain |> List.collect bullet
                  (if plain.IsEmpty then [] else [ "" ])
                  headings
                  |> List.collect (fun h ->
                      [ "**" + text h + ":**"; "" ]
                      @ (xs |> List.filter (fun a -> a.Arg.HelpHeading = Some h) |> List.collect bullet)
                      @ [ "" ]) ]
                |> List.concat

        let table (rows: (string * string) list) : string list =
            [ "| Command | Description |"; "| --- | --- |" ]
            @ (rows |> List.map (fun (a, b) -> "| " + cell a + " | " + cell b + " |"))

        /// A paragraph per blank-line-separated block, each followed by a blank line.
        let paragraphs (ps: string list) : string list = ps |> List.collect (fun p -> [ text p; "" ])

        let examples (ex: (string * string) list) : string list =
            if ex.IsEmpty then
                []
            else
                [ "**Examples:**"; "" ]
                @ fenced (ex |> List.collect (fun (line, d) -> (if d = "" then [] else [ "# " + d.Replace("\n", " ") ]) @ [ line ]))
                @ [ "" ]

    /// The body of one command's section: description, usage, aliases, subcommands, args, examples. `link`
    /// gives the target of a link to another command.
    let private mdBody (link: DocNode -> string) (n: DocNode) : string list =
        let subRows =
            n.Subs
            |> List.map (fun s ->
                let aliases =
                    if s.Cmd.CommandAliases.IsEmpty then ""
                    else " (alias " + (s.Cmd.CommandAliases |> List.map Md.cellCode |> String.concat ", ") + ")"
                "[" + Md.cellCode s.Cmd.Name + "](" + link s + ")" + aliases,
                Md.text (defaultArg s.Cmd.About "") + (if s.Cmd.HiddenCommand then " *(hidden)*" else ""))
        [ (if n.Cmd.HiddenCommand then [ "*Hidden command.*"; "" ] else [])
          (match n.Cmd.About with
           | Some a -> [ Md.text a; "" ]
           | None -> [])
          Md.paragraphs (n.Description |> List.filter (fun d -> Some d <> n.Cmd.About))
          [ "**Usage:** " + Md.code n.Usage; "" ]
          (if n.Cmd.CommandAliases.IsEmpty then []
           else [ "**Aliases:** " + (n.Cmd.CommandAliases |> List.map Md.code |> String.concat ", "); "" ])
          (if subRows.IsEmpty then [] else [ "**Subcommands:**"; "" ] @ Md.table subRows @ [ "" ])
          Md.argList "Arguments" n.Positionals
          Md.argList "Options" n.Options
          Md.argList "Inherited options" n.Inherited
          Md.examples n.Cmd.Examples ]
        |> List.concat

    let private trimEnd (lines: string list) : string =
        (String.concat "\n" lines).TrimEnd('\n') + "\n"

    /// Markdown reference docs for the whole tree in one document: a title, the version, a table of every
    /// command linking to its section (`## app remote add`, anchor `#app-remote-add`), then a section per
    /// command with its usage, aliases, subcommands, arguments, options (a list: possible values and notes
    /// do not fit a table), inherited options and examples. Renders on GitHub.
    let markdown (o: MarkdownOptions) (app: App) : string =
        let cmd = app.Command
        let root = DocModel.build (Defaults.messagesOf app.Options) o.IncludeHidden app.Command
        let all = flatten root
        let anchor (n: DocNode) = "#" + Md.slug (String.concat " " n.Path)
        let title = defaultArg o.Title (cmd.Name + " reference")
        let index =
            if all.Length < 2 then
                []
            else
                [ "## Commands"; "" ]
                @ Md.table (all |> List.map (fun n -> "[" + Md.cellCode (String.concat " " n.Path) + "](" + anchor n + ")", Md.text (defaultArg n.Cmd.About "")))
                @ [ "" ]
        [ [ "# " + Md.text title; "" ]
          (match cmd.About with
           | Some a -> [ Md.text a; "" ]
           | None -> [])
          (match cmd.VersionText with
           | Some v -> [ "**Version:** " + Md.code v; "" ]
           | None -> [])
          index
          all
          |> List.collect (fun n ->
              [ "## " + Md.text (String.concat " " n.Path); "" ]
              @ mdBody anchor n) ]
        |> List.concat
        |> trimEnd

    /// One Markdown file per command, as `(file name, content)`: `app.md`, `app-remote.md`. Each file links to
    /// its parent and to its subcommands' files, so the set works as a folder of docs (`docs/cli/`).
    let markdownFiles (o: MarkdownOptions) (app: App) : (string * string) list =
        let root = DocModel.build (Defaults.messagesOf app.Options) o.IncludeHidden app.Command
        let file (n: DocNode) = stem n + ".md"
        let rec go (parent: DocNode option) (n: DocNode) : (string * string) list =
            let content =
                [ [ "# " + Md.text (String.concat " " n.Path); "" ]
                  (match parent with
                   | Some p -> [ "Parent: [" + Md.code (String.concat " " p.Path) + "](" + file p + ")"; "" ]
                   | None -> [])
                  (match parent, n.Cmd.VersionText with
                   | None, Some v -> [ "**Version:** " + Md.code v; "" ]
                   | _ -> [])
                  mdBody file n ]
                |> List.concat
                |> trimEnd
            (file n, content) :: (n.Subs |> List.collect (go (Some n)))
        go None root

    /// Replace the text between two marker lines, to keep a README section up to date:
    /// `replaceBetween "<!-- docs:start -->" "<!-- docs:end -->" (Docs.markdown ...) readme`. The markers are
    /// kept; what was between them is replaced by `replacement` on lines of its own. `Error` when a marker is
    /// missing, the end comes before the start, or the start marker occurs more than once. Running it again
    /// with the same replacement changes nothing.
    let replaceBetween (startMarker: string) (endMarker: string) (replacement: string) (text: string) : Result<string, string> =
        // Ordinal search written out: `IndexOf(string, StringComparison)` is not available under Fable, and the
        // culture-sensitive `IndexOf(string)` could mismatch markers on .NET.
        let indexOf (sub: string) (from: int) : int =
            let mutable i = from
            let mutable found = -1
            while found < 0 && i + sub.Length <= text.Length do
                if String.CompareOrdinal(text, i, sub, 0, sub.Length) = 0 then found <- i else i <- i + 1
            found
        if startMarker = "" || endMarker = "" then
            Error "the markers must not be empty"
        else
            let s = indexOf startMarker 0
            if s < 0 then
                Error("start marker not found: " + startMarker)
            else
                let after = s + startMarker.Length
                if indexOf startMarker after >= 0 then
                    Error("start marker found more than once: " + startMarker)
                else
                    let e = indexOf endMarker after
                    if e < 0 then
                        Error("end marker not found after the start marker: " + endMarker)
                    else
                        Ok(text.Substring(0, after) + "\n" + replacement.Trim('\n') + "\n" + text.Substring e)

    // ---------------------------------------------------------------- JSON

    module private Json =
        let str (s: string) : JsonValue = JsonValue.String s
        let strOpt (s: string option) : JsonValue = match s with Some s -> JsonValue.String s | None -> JsonValue.Null
        let strs (xs: string list) : JsonValue = JsonValue.Array(xs |> List.map JsonValue.String |> Array.ofList)
        let arr (xs: JsonValue list) : JsonValue = JsonValue.Array(Array.ofList xs)
        let obj (kvs: (string * JsonValue) list) : JsonValue = JsonValue.Record(Array.ofList kvs)

    /// The version of the JSON format written by `Docs.spec`. It is the `specVersion` field of the document:
    /// fields are only added within a version; renaming or removing one means a new number.
    let specVersion : int = 1

    let private actionName (a: ArgAction) : string =
        match a with
        | Set -> "set"
        | Append -> "append"
        | SetTrue -> "setTrue"
        | SetFalse -> "setFalse"
        | Count -> "count"
        | Help -> "help"
        | Version -> "version"

    let private hintName (h: ValueHint) : string =
        match h with
        | AnyPath -> "anyPath"
        | FilePath -> "filePath"
        | DirPath -> "dirPath"
        | FileWithExt _ -> "fileWithExt"
        | Other -> "other"

    let private specArg (inc: bool) (d: HelpArg) : JsonValue =
        let a = d.Arg
        let kind = if a.Index.IsSome then "positional" elif Arg.takesValue a then "option" else "flag"
        let extensions = match a.ValueHint with Some(FileWithExt xs) -> xs | _ -> []
        Json.obj(
            [ "id", JsonValue.String a.Id
              "kind", JsonValue.String kind
              "action", JsonValue.String(actionName a.Action)
              "builtin", JsonValue.Boolean d.Builtin
              "short", (match a.Short with Some c -> JsonValue.String(string c) | None -> JsonValue.Null)
              "long", Json.strOpt a.Long
              "aliases", Json.strs a.Aliases
              "index", (match a.Index with Some i -> JsonValue.Integer i | None -> JsonValue.Null)
              "valueName", (if Arg.takesValue a then JsonValue.String(Help.valueNameOf a) else JsonValue.Null)
              "help", Json.strOpt (Help.shortText a)
              "longHelp", Json.strOpt a.LongHelp
              "required", JsonValue.Boolean a.Required
              "global", JsonValue.Boolean a.Global
              "hidden", JsonValue.Boolean(Arg.hiddenEverywhere a)
              "multiple", JsonValue.Boolean(a.Action = Append || a.MaxValues > 1)
              "minValues", JsonValue.Integer a.MinValues
              "maxValues", (if a.MaxValues >= CompletionModel.unbounded then JsonValue.Null else JsonValue.Integer a.MaxValues)
              "delimiter", (match a.Delimiter with Some c -> JsonValue.String(string c) | None -> JsonValue.Null)
              "default", Json.strOpt (Arg.defaultOf a)
              "defaultMissing", Json.strOpt a.DefaultMissing
              "env", Json.strOpt a.Env
              "negatable", JsonValue.Boolean a.Negatable
              "requireEquals", JsonValue.Boolean a.RequireEquals
              "ignoreCase", JsonValue.Boolean a.IgnoreCase
              "possibleValues",
              Json.arr(
                  a.PossibleValues
                  |> List.filter (fun pv -> inc || not pv.Hidden)
                  |> List.map (fun pv ->
                      Json.obj
                          [ "name", JsonValue.String pv.Name
                            "help", Json.strOpt pv.Help
                            "aliases", Json.strs pv.Aliases
                            "hidden", JsonValue.Boolean pv.Hidden ])
              )
              "valueHint", (match a.ValueHint with Some h -> JsonValue.String(hintName h) | None -> JsonValue.Null)
              "extensions", Json.strs extensions
              "helpHeading", Json.strOpt a.HelpHeading
              "requires", Json.strs a.Requires
              "conflictsWith", Json.strs a.ConflictsWith
              "requiredUnless", Json.strs a.RequiredUnless
              "groups", Json.strs a.Group
              "exclusive", JsonValue.Boolean a.Exclusive ]
            @ (match d.Config with
               | Some k -> [ "config", JsonValue.String k ]
               | None -> [])
            // Only when the arg has visible short aliases, so the output of a spec without any is unchanged.
            @ (if a.VisibleShortAliases.IsEmpty then []
               else [ "shortAliases", Json.strs (a.VisibleShortAliases |> List.map string) ])
        )

    let rec private specNode (inc: bool) (isRoot: bool) (n: DocNode) : JsonValue =
        let c = n.Cmd
        Json.obj(
            (if isRoot then [ "specVersion", JsonValue.Integer specVersion ] else [])
            @ [ "name", JsonValue.String c.Name
                "aliases", Json.strs c.CommandAliases
                "about", Json.strOpt c.About
                "longAbout", Json.strOpt c.LongAbout
                "version", Json.strOpt c.VersionText
                "author", Json.strOpt c.Author
                "hidden", JsonValue.Boolean c.HiddenCommand
                "usage", JsonValue.String n.Usage
                "subcommandRequired", JsonValue.Boolean c.SubcommandRequired
                "args", Json.arr((n.Positionals @ n.Options) |> List.map (specArg inc))
                "groups",
                Json.arr(
                    ArgGroup.all c
                    |> List.map (fun g ->
                        Json.obj
                            [ "id", JsonValue.String g.GroupId
                              "members", Json.strs g.Members
                              "required", JsonValue.Boolean g.GroupRequired
                              "multiple", JsonValue.Boolean g.Multiple ])
                )
                "examples",
                Json.arr(c.Examples |> List.map (fun (line, desc) -> Json.obj [ "command", JsonValue.String line; "description", JsonValue.String desc ]))
                "commands", Json.arr(n.Subs |> List.map (specNode inc false)) ]
        )

    /// A machine-readable description of the whole command tree as JSON, for external completion engines
    /// (carapace, Fig, usage) and AI agents: names, aliases, usage, args (kind, names, value name, required,
    /// default, env, possible values with descriptions, relationships), groups, examples and subcommands. The
    /// schema is documented in the reference and versioned by the root's `specVersion`. Built with `Flexi.Json`: no
    /// `System.Text.Json`, so it is reflection-free and Fable-safe. Inherited global args are listed once, on
    /// the command that declares them (`"global": true`); `-h` / `-V` are listed with `"builtin": true`.
    let spec (o: SpecOptions) (app: App) : string =
        (specNode o.IncludeHidden true (DocModel.build (Defaults.messagesOf app.Options) o.IncludeHidden app.Command)).ToString(true) + "\n"

    /// What a plugin prints for `--flap-describe`: `{ "flapPlugin": 1, "host", "name", "version", ["minHostApi"],
    /// "contractFlag": true, "command": <what `spec` prints> }`. `host` is `"*"` for a plugin of any host.
    /// `contractFlag` says the plugin reads the contract from the `--flap-contract` words (`PluginHost.peel`).
    let internal pluginEnvelope (host: string) (minHostApi: int option) (app: App) : string =
        let cmd = app.Command
        Json.obj(
            [ "flapPlugin", JsonValue.Integer PluginHost.version
              "host", JsonValue.String host
              "name", JsonValue.String cmd.Name
              "version", Json.strOpt cmd.VersionText ]
            @ (match minHostApi with
               | Some n -> [ "minHostApi", JsonValue.Integer n ]
               | None -> [])
            @ [ "contractFlag", JsonValue.Boolean true
                "command", specNode false true (DocModel.build (Defaults.messagesOf app.Options) false app.Command) ]
        ).ToString(true) + "\n"
