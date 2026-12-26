namespace Flap.Cli

open System
open System.IO

/// What a directory entry is; for a symlink, what it leads to.
[<RequireQualifiedAccess>]
type EntryKind =
    | File
    | Directory
    /// Neither, as far as can be told: a broken link, or an entry that cannot be read.
    | Unknown

/// One entry of a directory, as `flap file` lists it.
type Entry =
    { /// The name, without the directory.
      Name: string
      /// What it is, following a symlink: a link to a directory is a `Directory`.
      Kind: EntryKind
      /// The size in bytes of a file (of the target, for a symlink).
      Size: int64 option
      /// The permissions (of the target, for a symlink); `None` on Windows.
      Mode: UnixFileMode option
      /// Where a symlink points, as it was written.
      Link: string option
      /// Left out unless `--all` is given: the hidden attribute on Windows, a leading dot elsewhere.
      Hidden: bool
      /// Why the entry could not be read. It is still listed.
      Error: string option }

/// The directories of the machine as `flap file` needs them, so tests can give their own (see `Ports.Files`).
/// Paths are absolute.
type FileSystem =
    { /// The working directory.
      Current: unit -> string
      /// The entries of a directory, in any order, or why it cannot be read. An entry that cannot be read is an
      /// entry with an `Error`: it does not make the rest go away.
      List: string -> Result<Entry list, string>
      /// The entry at a path, or `None` when there is nothing there.
      Find: string -> Entry option }

module FileSystem =

    // The reason alone: .NET's messages repeat the path, which is on screen already.
    let internal reason (ex: exn) : string =
        match ex with
        | :? UnauthorizedAccessException -> "permission denied"
        | :? FileNotFoundException
        | :? DirectoryNotFoundException -> "not found"
        | _ -> ex.Message

    let private read (isWindows: bool) (path: string) : Entry =
        let name =
            match Path.GetFileName path with
            | "" -> path
            | n -> n

        let dotted = not isWindows && name.StartsWith '.'

        let blank =
            { Name = name
              Kind = EntryKind.Unknown
              Size = None
              Mode = None
              Link = None
              Hidden = dotted
              Error = None }

        try
            let info = FileInfo path
            let link = Option.ofObj info.LinkTarget
            // `Exists` follows links, where `info` describes the link itself.
            let kind =
                if Directory.Exists path then EntryKind.Directory
                elif link.IsNone then EntryKind.File
                else
                    match info.ResolveLinkTarget true with
                    | null -> EntryKind.Unknown
                    | target when target.Exists -> EntryKind.File
                    | _ -> EntryKind.Unknown

            let entry =
                { blank with
                    Kind = kind
                    Link = link
                    // throws when the entry cannot be read, unlike `info.Attributes`
                    Hidden = if isWindows then (File.GetAttributes path).HasFlag FileAttributes.Hidden else dotted }

            if kind = EntryKind.Unknown then
                { entry with Error = Some "broken link" }
            else
                let target =
                    if link.IsSome then
                        match info.ResolveLinkTarget true with
                        | null -> path
                        | t -> t.FullName
                    else
                        path

                { entry with
                    Size = (if kind = EntryKind.File then Some (FileInfo target).Length else None)
                    Mode = (if isWindows then None else Some(File.GetUnixFileMode target)) }
        with ex ->
            let isLink = try not (isNull (FileInfo path).LinkTarget) with _ -> false
            { blank with
                Kind = (if Directory.Exists path then EntryKind.Directory else EntryKind.Unknown)
                Link = (if isLink then Some (FileInfo path).LinkTarget else None)
                Error = Some(if isLink then "broken link" else reason ex) }

    let private list (isWindows: bool) (directory: string) : Result<Entry list, string> =
        // Nothing is skipped: hidden entries are the caller's choice, and one that cannot be read is still named.
        let everything =
            EnumerationOptions(AttributesToSkip = enum<FileAttributes> 0, IgnoreInaccessible = false, RecurseSubdirectories = false)

        try
            Directory.GetFileSystemEntries(directory, "*", everything)
            |> List.ofArray
            |> List.map (read isWindows)
            |> Ok
        with ex ->
            Error(reason ex)

    let private find (isWindows: bool) (path: string) : Entry option =
        let isLink = try not (isNull (FileInfo path).LinkTarget) with _ -> false
        if Directory.Exists path || File.Exists path || isLink then Some(read isWindows path) else None

    /// The real one.
    let system (isWindows: bool) : FileSystem =
        { Current = Directory.GetCurrentDirectory
          List = list isWindows
          Find = find isWindows }
