namespace Flap

open System
open System.Text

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

        let segs (ss: Help.Seg list) : string =
            ss
            |> List.map (fun s ->
                match s with
                | Help.Lit t -> text t
                | Help.Name t -> bold t
                | Help.Ph t -> italic t)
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

    let private valueEntries (a: DocArg) : string list =
        if a.Values.IsEmpty then
            []
        else
            let entry (v: DocValue) =
                let extra =
                    (if v.Aliases.IsEmpty then "" else " [aliases: " + String.concat ", " v.Aliases + "]")
                    + (if v.Hidden then " (hidden)" else "")
                [ ".TP"; Roff.bold v.Name; Roff.text (defaultArg v.Help "" + extra) ]
            ".RS" :: (a.Values |> List.collect entry) @ [ ".RE" ]

    /// One option or argument as a `.TP` entry; the bracketed notes end its last paragraph.
    let private argEntry (a: DocArg) : string list =
        let paras = a.Paragraphs |> List.map Roff.text
        let paras =
            match noteText a |> Option.map Roff.text, List.rev paras with
            | None, _ -> paras
            | Some n, [] -> [ n ]
            | Some n, last :: before -> List.rev ((last + " " + n) :: before)
        ".TP" :: Roff.segs a.Label :: intersperse ".sp" paras @ valueEntries a

    /// A section of entries; args with a help heading go under `.SS` of their own.
    let private argSection (title: string) (xs: DocArg list) : string list =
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
    let private envOf (nodes: DocNode list) : (string * DocArg) list =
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
    let manPages (o: ManOptions) (cmd: Command) : (string * string) list =
        let root = DocModel.build o.IncludeHidden cmd
        let rec go (parent: DocNode option) (n: DocNode) =
            (pageName o n, pageOf o root parent n) :: (n.Subs |> List.collect (go (Some n)))
        go None root

    /// The whole command tree in one page: the root command's sections, then a COMMANDS section with a
    /// subsection for every subcommand (usage, description, options, examples), then ENVIRONMENT and EXIT STATUS.
    let man (o: ManOptions) (cmd: Command) : string =
        let root = DocModel.build o.IncludeHidden cmd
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
