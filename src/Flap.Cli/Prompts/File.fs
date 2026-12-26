/// `flap file [PATH]`: browse the directories and print the path of what is picked. The list is drawn on stderr
/// with keys from the terminal, and only paths go to stdout. Stdin is never read. With nobody to ask the
/// `--default` is taken, or the run exits 3.
module Flap.Cli.Prompts.FileCmd

open System.IO
open Flap
open Flap.Console
open Flap.Cli
open Flap.Cli.Prompts.Shared
open Flap.Tui

// ---- options ----------------------------------------------------------------------------------------------

let private pathArg : ArgKey<string> =
    Arg.create "path"
    |> Arg.positional 1
    |> Arg.valueName "PATH"
    |> Arg.valueHint AnyPath
    |> Arg.help "The directory to start in, or a file to start on (default: the working directory)"
    |> Arg.typed Value.string

let private flag (name: string) (help: string) : Arg = Arg.create name |> Arg.long name |> Arg.flag |> Arg.help help

let private fileFlag : Arg = flag "file" "Pick files (the default without --directory; give both to pick either)"

let private directoryFlag : Arg =
    flag "directory" "Pick directories: Enter picks one, Right goes into it, and '.' is the directory you are in. Files are left out unless --file is given too"

let private allFlag : Arg = flag "all" "Show hidden entries too"

let private multiFlag : Arg =
    flag "multi" "Pick any number of paths, also from several directories: Space toggles one, Enter confirms (with none selected, the row under the cursor); each is printed on its own line"

let private globArg : ArgKey<string> =
    Arg.create "glob"
    |> Arg.long "glob"
    |> Arg.append
    |> Arg.valueName "PATTERN"
    |> Arg.help "Show only files whose name matches: * is any text, ? any one character, case ignored; repeat it for more patterns. Directories always show"
    |> Arg.typed Value.string

let private headerArg : ArgKey<string> =
    Arg.create "header"
    |> Arg.long "header"
    |> Arg.valueName "TEXT"
    |> Arg.help "The question shown above the list (default: 'Choose a file', or 'Choose a directory' with --directory)"
    |> Arg.typed Value.string

let private defaultHeight = 10
let private fileHeight : ArgKey<int> = heightArg defaultHeight
let private sizeFlag : Arg = flag "size" "Show the size of files"
let private permissionsFlag : Arg = flag "permissions" "Show the permissions, as in ls -l (nothing on Windows)"

let private relativeFlag : Arg =
    flag "relative" "Print paths relative to the working directory, instead of absolute ones"

let private defaultArg : ArgKey<string> =
    Arg.create "default"
    |> Arg.long "default"
    |> Arg.append
    |> Arg.valueName "PATH"
    |> Arg.valueHint AnyPath
    |> Arg.help "The path the cursor starts on, and the answer with nobody to ask; with --multi, repeat it for each path that starts selected"
    |> Arg.typed Value.string

// ---- what was asked ---------------------------------------------------------------------------------------

/// What `flap file` was asked to do, its paths absolute and checked.
type Browse =
    { Header: string
      /// The directory to start in.
      Start: string
      /// The path the cursor starts on.
      Focus: string option
      Defaults: string list
      /// What can be picked.
      Files: bool
      Directories: bool
      All: bool
      Multi: bool
      Globs: string list
      Height: int
      Size: bool
      Permissions: bool }

let private usage (message: string) : HandlerError = HandlerError.fail message |> HandlerError.withCode ExitCode.usage

let private parentOf (path: string) : string option = Path.GetDirectoryName path |> Option.ofObj

let private absolute (cwd: string) (path: string) : string =
    Path.TrimEndingDirectorySeparator(Path.GetFullPath(path, cwd))

let private map (files: FileSystem) (ctx: Context) : Result<Browse, HandlerError> =
    let cwd = files.Current()
    let directories = Context.flag "directory" ctx
    let wantsFiles = Context.flag "file" ctx || not directories
    let multi = Context.flag "multi" ctx

    let checkDefault (given: string) : Result<string, HandlerError> =
        let wrong (why: string) = Error(usage ("--default '" + given + "' " + why))
        let path = if given = "" then "" else absolute cwd given

        match (if path = "" then None else files.Find path) with
        | None -> wrong "does not exist"
        | Some e ->
            match e.Kind with
            | EntryKind.File when not wantsFiles -> wrong "is a file, and --directory picks directories"
            | EntryKind.Directory when not directories -> wrong "is a directory (--directory picks those)"
            | EntryKind.Unknown -> wrong ("cannot be picked: " + Option.defaultValue "cannot be read" e.Error)
            | _ -> Ok path

    let defaults =
        List.foldBack
            (fun d acc ->
                match checkDefault d, acc with
                | Error e, _ -> Error e
                | Ok _, Error e -> Error e
                | Ok p, Ok ps -> Ok(p :: ps))
            (Context.getAll defaultArg ctx)
            (Ok [])

    // The directory to start in, and the entry to start on when PATH is not a directory.
    let start =
        match Context.tryGet pathArg ctx with
        | None -> Ok None
        | Some given ->
            let path = absolute cwd given

            match files.Find path with
            | None -> Error(usage ("'" + given + "' does not exist"))
            | Some e when e.Kind = EntryKind.Directory -> Ok(Some(path, None))
            | Some _ -> Ok(Some(parentOf path |> Option.defaultValue path, Some path))

    match start, defaults with
    | Error e, _
    | _, Error e -> Error e
    | _, Ok(_ :: _ :: _) when not multi -> Error(usage "more than one --default needs --multi")
    | Ok start, Ok defaults ->
        let first = List.tryHead defaults

        let directory, focus =
            match start, first with
            | Some(d, on), Some f when parentOf f = Some d || on.IsNone -> d, Some f
            | Some(d, on), _ -> d, on
            | None, Some f -> parentOf f |> Option.defaultValue f, Some f
            | None, None -> cwd, None

        Ok
            { Header =
                Context.tryGet headerArg ctx
                |> Option.defaultValue (if wantsFiles then "Choose a file" else "Choose a directory")
              Start = directory
              Focus = focus
              Defaults = List.distinct defaults
              Files = wantsFiles
              Directories = directories
              All = Context.flag "all" ctx
              Multi = multi
              Globs = Context.getAll globArg ctx
              Height = Context.tryGet fileHeight ctx |> Option.defaultValue defaultHeight
              Size = Context.flag "size" ctx
              Permissions = Context.flag "permissions" ctx }

// ---- the rows ---------------------------------------------------------------------------------------------

/// A row of the list: an entry, or (with `--directory`) `.` for the directory itself.
type Row =
    { Path: string
      Entry: Entry
      /// It is the `.` row.
      Here: bool }

/// Where the browser is. The entries are read when a directory is entered, not on every key.
type State =
    { Directory: string
      /// The entries, directories first, each group by name; or why the directory cannot be read.
      Listing: Result<Entry list, string>
      Query: string
      Picker: Picker
      /// The paths selected with `--multi`, in any directory.
      Selected: Set<string>
      /// A path shown even when it is hidden or no glob matches it: the one started on, or the one just left.
      Focus: string option }

let private matchesGlob (globs: string list) (name: string) : bool =
    globs.IsEmpty
    || globs |> List.exists (fun g -> Enumeration.FileSystemName.MatchesSimpleExpression(System.MemoryExtensions.AsSpan g, System.MemoryExtensions.AsSpan name, true))

let private pickable (cmd: Browse) (row: Row) : bool =
    match row.Entry.Kind with
    | EntryKind.File -> cmd.Files
    | EntryKind.Directory -> cmd.Directories
    | EntryKind.Unknown -> false

/// The rows in view: the entries `--all`, `--glob` and what can be picked leave, narrowed by the typed filter.
let private rowsOf (cmd: Browse) (state: State) : Row list =
    let wanted (row: Row) =
        let e = row.Entry
        let kind = e.Kind <> EntryKind.File || cmd.Files
        let shown = (cmd.All || not e.Hidden) && (e.Kind = EntryKind.Directory || matchesGlob cmd.Globs e.Name)
        kind && (shown || state.Focus = Some row.Path)

    let entries =
        match state.Listing with
        | Error _ -> []
        | Ok entries ->
            entries
            |> List.map (fun e -> { Path = Path.Combine(state.Directory, e.Name); Entry = e; Here = false })
            |> List.filter wanted

    if state.Query <> "" then
        Viewport.filter (fun r -> r.Entry.Name) entries state.Query |> List.map snd
    elif cmd.Directories then
        let here =
            { Name = "."; Kind = EntryKind.Directory; Size = None; Mode = None; Link = None; Hidden = false; Error = None }

        { Path = state.Directory; Entry = here; Here = true } :: entries
    else
        entries

// ---- drawing ----------------------------------------------------------------------------------------------

/// A name as it is drawn: escape sequences dropped, line breaks marked and other control characters as `?`, so a
/// file's name cannot move the cursor or colour the screen. What is printed is the name itself.
let clean (glyphs: GlyphSet) (name: string) : string =
    Choose.label glyphs (Width.stripAnsi name) |> String.map (fun c -> if System.Char.IsControl c then '?' else c)

/// `drwxr-xr-x`, as `ls -l` writes it (without the set-id and sticky bits).
let permissions (kind: EntryKind) (link: bool) (mode: UnixFileMode) : string =
    let bits = int mode

    let letters =
        [ 8 .. -1 .. 0 ]
        |> List.map (fun i -> if bits &&& (1 <<< i) <> 0 then string "xwr".[i % 3] else "-")
        |> String.concat ""

    (if link then "l" elif kind = EntryKind.Directory then "d" else "-") + letters

// The columns come before the name, so a narrow terminal cuts the name and they stay aligned.
let private label (cmd: Browse) (glyphs: GlyphSet) (hasModes: bool) (row: Row) : string =
    let e = row.Entry

    let mode =
        if not (cmd.Permissions && hasModes) then ""
        else
            match e.Mode with
            | Some m -> permissions e.Kind e.Link.IsSome m + "  "
            | None -> String.replicate 12 " "

    let size =
        if not cmd.Size then ""
        else Width.pad Align.Right 8 (e.Size |> Option.map Format.bytes |> Option.defaultValue "") + "  "

    let name = clean glyphs e.Name + (if e.Kind = EntryKind.Directory && not row.Here then "/" else "")
    let arrow = if glyphs = GlyphSet.Ascii then " -> " else " → "
    let target = e.Link |> Option.map (fun t -> arrow + clean glyphs t) |> Option.defaultValue ""
    let error = e.Error |> Option.map (fun why -> " (" + clean glyphs why + ")") |> Option.defaultValue ""
    mode + size + name + target + error

// Why there is nothing to show, for a directory that could be read.
let private emptyText (cmd: Browse) (entries: Entry list) (query: string) : string =
    if query <> "" then "no matches"
    elif entries.IsEmpty then "empty directory"
    elif entries |> List.forall (fun e -> e.Hidden) then "only hidden entries (--all shows them)"
    else "no files match " + String.concat " " cmd.Globs

let private pickerOptions (cmd: Browse) (label: Row -> string) : PickerOptions<Row> =
    { Picker.options label with
        Multi = cmd.Multi
        ShowPosition = cmd.Height > 1 }

// The lines the list takes, its position line included, on a terminal `terminal` rows tall: `--height` rows, fewer
// when they do not fit under the question and the directory.
let private box (cmd: Browse) (count: int) (terminal: int) : int =
    let wanted = if count > cmd.Height && cmd.Height > 1 then cmd.Height + 1 else cmd.Height
    max 1 (min wanted (terminal - 2))

// The picker with the selected paths as its chosen rows.
let private pickerOf (state: State) (rows: Row list) : Picker =
    let chosen =
        if state.Selected.IsEmpty then Set.empty
        else
            rows
            |> List.mapi (fun i r -> i, r)
            |> List.filter (fun (_, r) -> state.Selected.Contains r.Path)
            |> List.map fst
            |> Set.ofList

    { state.Picker with Chosen = chosen }

let private view (cmd: Browse) (look: Look) (width: int) (terminal: int) (state: State) : string list =
    let styled element text = Style.renderAt look.Level (Theme.styleOf element look.Theme) text
    let ellipsis = Symbols.glyph look.Glyphs Symbol.Ellipsis
    let cut = Width.truncateWith ellipsis (width - 1)
    let rows = rowsOf cmd state

    let tail =
        if state.Query <> "" then
            clean look.Glyphs state.Query
        elif cmd.Multi then
            styled ThemeElement.Muted "(space toggles, type to filter)"
        else
            styled ThemeElement.Muted "(type to filter, left: up, right: in)"

    let head =
        Style.renderAt look.Level (Style.bold (Theme.styleOf ThemeElement.Accent look.Theme)) "?"
        + " "
        + Style.renderAt look.Level (Style.bold Style.empty) cmd.Header
        + " "
        + (if state.Query <> "" then styled ThemeElement.Muted (Symbols.glyph look.Glyphs Symbol.Prompt) + " " else "")
        + tail

    // A long path loses its start: the end says where you are.
    let where =
        let count = if state.Selected.IsEmpty then "" else " (" + string state.Selected.Count + " selected)"
        let path = clean look.Glyphs state.Directory
        let room = max 1 (width - 3 - Width.display count)

        let shown =
            if Width.display path <= room then path
            else ellipsis + Width.takeEndColumns (max 1 (room - Width.display ellipsis)) path

        "  " + styled ThemeElement.Muted (shown + count)

    let note text = "  " + styled ThemeElement.Muted text

    let body =
        if rows.IsEmpty then
            match state.Listing with
            | Error _ -> []
            | Ok entries -> [ note (emptyText cmd entries state.Query) ]
        else
            let hasModes = rows |> List.exists (fun r -> r.Entry.Mode.IsSome)
            let options = pickerOptions cmd (label cmd look.Glyphs hasModes)
            (Picker.view options look true width (box cmd rows.Length terminal) rows "" (pickerOf state rows)).Lines

    let error =
        match state.Listing with
        | Error why -> [ "  " + styled ThemeElement.Failure ("cannot read this directory: " + clean look.Glyphs why) ]
        | Ok _ -> []

    [ cut head; cut where ] @ (error @ body |> List.map (Width.truncateWith ellipsis width))

// ---- keys -------------------------------------------------------------------------------------------------

// Go to `directory`, with the cursor on `focus` when it is there.
let private goTo (cmd: Browse) (list: string -> Result<Entry list, string>) (directory: string) (focus: string option) (state: State) : State =
    let order (e: Entry) = (if e.Kind = EntryKind.Directory then 0 else 1), e.Name.ToLowerInvariant(), e.Name

    let next =
        { state with
            Directory = directory
            Listing = list directory |> Result.map (List.sortBy order)
            Query = ""
            Picker = Picker.empty
            Focus = focus }

    let cursor =
        focus
        |> Option.bind (fun f -> rowsOf cmd next |> List.tryFindIndex (fun r -> r.Path = f))
        |> Option.defaultValue 0

    { next with Picker = { next.Picker with Cursor = cursor } }

let private update (cmd: Browse) (list: string -> Result<Entry list, string>) (terminal: int) (key: Key) (state: State) : PromptStep<State, string list> =
    let rows = rowsOf cmd state
    let options = pickerOptions cmd (fun _ -> "")
    let current = Picker.current options rows "" state.Picker |> Option.map snd
    let filterBy query = PromptStep.Continue { state with Query = query; Picker = Picker.reset state.Picker }

    let enter () =
        match current with
        | Some row when row.Entry.Kind = EntryKind.Directory && not row.Here ->
            PromptStep.Continue(goTo cmd list row.Path None state)
        | _ -> PromptStep.Continue state

    // By the path's text, so leaving a linked directory goes back to where the link is.
    let up () =
        match parentOf state.Directory with
        | Some parent -> PromptStep.Continue(goTo cmd list parent (Some state.Directory) state)
        | None -> PromptStep.Continue state

    match key with
    | Key.Ctrl 'c' -> PromptStep.Abort
    | Key.Escape when state.Selected.IsEmpty -> PromptStep.Abort
    | Key.Escape -> PromptStep.Continue { state with Selected = Set.empty }
    | Key.Enter when not state.Selected.IsEmpty -> PromptStep.Done(List.ofSeq state.Selected)
    | Key.Enter ->
        match current with
        | Some row when pickable cmd row -> PromptStep.Done [ row.Path ]
        | _ -> enter ()
    | Key.Right -> enter ()
    | Key.Left -> up ()
    | Key.Backspace when state.Query = "" -> up ()
    | Key.Backspace -> filterBy (Width.dropLastGrapheme state.Query)
    | Key.Ctrl 'u' -> filterBy ""
    | Key.Ctrl 'w' -> filterBy (EditBuffer.deleteWordLeft (EditBuffer.ofText state.Query)).Text
    | Key.Character c when not (cmd.Multi && c = ' ') -> filterBy (state.Query + string c)
    | _ ->
        let picker = pickerOf state rows |> Picker.withHeight options (box cmd rows.Length terminal)
        let next = (Picker.update options rows "" (KeyPress.ofKey key) picker).State

        let selected =
            if next.Chosen = picker.Chosen then
                state.Selected
            else
                rows
                |> List.mapi (fun i r -> i, r)
                |> List.fold
                    (fun (s: Set<string>) (i, r) -> if next.Chosen.Contains i && pickable cmd r then s.Add r.Path else s.Remove r.Path)
                    state.Selected

        PromptStep.Continue { state with Picker = next; Selected = selected }

/// The browser as a prompt; its answer is the absolute paths picked. `list` reads a directory, called once each
/// time one is entered. `shown` is how an answer reads in the line left behind.
let machine (cmd: Browse) (list: string -> Result<Entry list, string>) (shown: string -> string) : PromptMachine<State, string list> =
    let blank =
        { Directory = cmd.Start
          Listing = Ok []
          Query = ""
          Picker = Picker.empty
          Selected = (if cmd.Multi then Set.ofList cmd.Defaults else Set.empty)
          Focus = cmd.Focus }

    { Title = cmd.Header
      Init = goTo cmd list cmd.Start cmd.Focus blank
      Update = fun _ terminal key state -> update cmd list terminal key state
      View = view cmd
      Answer = fun picked -> picked |> List.map shown |> String.concat ", "
      Fallback = fun () -> if cmd.Defaults.IsEmpty then Error "no default" else Ok(cmd.Defaults |> Set.ofList |> List.ofSeq)
      HideCursor = true
      Reset = id }

let private run (ports: Ports) (ctx: Context) : Result<int, HandlerError> =
    match map ports.Files ctx with
    | Error e -> Error e
    | Ok cmd ->
        let screen = Env.ofContext ports ctx
        let e = env ports screen (answers ctx)
        let cwd = ports.Files.Current()

        let printed (path: string) =
            if not (Context.flag "relative" ctx) then
                path
            else
                // a name that starts with a dash must not read as an option of the next command
                match Path.GetRelativePath(cwd, path) with
                | p when p.StartsWith '-' -> Path.Combine(".", p)
                | p -> p

        // with nobody to ask no directory is read: the answer is the default
        let list = if Ask.usesKeys e then ports.Files.List else fun _ -> Ok []

        Ask.run e (machine cmd list (printed >> clean screen.Err.Glyphs))
        |> erase (clearing ports ctx) e
        |> finish (fun picked ->
            for path in picked do
                screen.Out.Write(printed path + "\n")
            ExitCode.ok)

/// The `file` command.
let command (ports: Ports) : Command =
    Command.create "file"
    |> Command.about "Browse the directories, pick a file and print its path"
    |> Command.argKey pathArg
    |> Command.arg fileFlag
    |> Command.arg directoryFlag
    |> Command.arg allFlag
    |> Command.arg multiFlag
    |> Command.argKey globArg
    |> Command.argKey headerArg
    |> Command.argKey fileHeight
    |> Command.arg sizeFlag
    |> Command.arg permissionsFlag
    |> Command.arg relativeFlag
    |> Command.argKey defaultArg
    |> Command.arg failIfNoTtyAlone
    |> Command.arg clearArg
    |> Command.handlerResult (run ports)
