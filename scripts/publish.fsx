#!/usr/bin/env -S dotnet fsi

// =================================================================================
// Publish Script
// =================================================================================
// This script automates the release of a .NET project that is published to NuGet and
// GitHub Releases by tag-triggered CI. It never talks to nuget.org or GitHub itself:
// pushing the v* tag is what starts the workflows.
//
// Normal release flow (when Unreleased changes exist):
// 1. Reads the current version from the --fsproj file (<Version> and
//    <PackageReleaseNotes> in its first <PropertyGroup>)
// 2. Extracts the "Unreleased" section from the package's CHANGELOG.md
// 3. Runs a preflight release build and test pass
// 4. Asks for the next version (see "Choosing the version" below), or takes it from --force/--bump
// 5. Updates CHANGELOG.md (stable releases only — prereleases leave it untouched
//    so entries roll forward into the eventual stable release):
//    - Moves "Unreleased" changes to a new versioned section
//    - Creates a new empty "Unreleased" section
// 6. Updates that file via XML APIs:
//    - Increments the <Version> tag
//    - Updates <PackageReleaseNotes> with escaped text content
// 7. Runs a final release build before any git operations
// 8. Stages, commits, and tags the release in Git
// 9. Optionally pushes the changes and tag to the remote repository
//
// Choosing the version:
//   Current version is stable (1.2.0):      Major / Minor / Patch, then whether it is a prerelease (a suffix).
//   Current version is a prerelease (1.2.0-beta1):
//     - Promote to stable (1.2.0), without bumping the version
//     - New prerelease suffix on the same version (1.2.0-beta2; the suffix number is incremented by default)
//     - Major / Minor / Patch, then whether it is a prerelease
//
// Interactive questions use the Flap.Console prompts (select, text, yes/no) and a spinner while building and
// testing; they are drawn on stderr. Without a terminal (CI, a pipe) the script fails instead of guessing,
// unless --force is given.
//
// Force mode (--force): a stable release with no questions. Needs --bump major|minor|patch when the current
// version is stable; when it is a prerelease, --bump is optional (without it the release is the promotion to
// stable, with it the bump is applied to the numeric part). It runs the preflight build and tests, then commits,
// tags and pushes main and the tag. Retagging (no Unreleased changes) is refused: it needs a typed confirmation.
//
// Retag flow (when there are no Unreleased changes):
// 1. Shows the latest commit hash and message
// 2. Asks whether to retag that commit with the current version
// 3. Prompts the user to type the current version to confirm
// 4. Runs a preflight release build and test pass
// 5. Warns that the local tag will be deleted and recreated, and the remote
//    tag will be force-pushed if the user chooses to push
// 6. Deletes the existing local tag (if present) and recreates it at HEAD
// 7. Optionally force-pushes the tag to the remote
//
// Arguments:
//   --dryrun         Simulate the process without making any changes to disk or git (--dry-run also works).
//   --force          Release without questions: stable only, commit + tag + push (see Force mode above).
//   --bump <kind>    major, minor or patch; only with --force.
//   --allow-dirty    Allow running with a dirty working tree.
//   --require-clean  Fail if the working tree is dirty.
//   --fsproj <path>  Relative path from repo root to the package's .fsproj, which holds
//                    <Version> and <PackageReleaseNotes> (required).
//   --changelog <path> Relative path from repo root to the package's CHANGELOG.md (required).
//   --tag-prefix <p> Prefix for the release tag, e.g. "flap-v" gives flap-v1.2.3 (required).
//                    Each package is released independently; the tag selects the package.
//   --solution <path> Relative path from repo root to the solution file (required).
//   --sync-file <path> --sync-pattern <regex>
//                    Optional, repeatable pair: after the version is bumped, the first capture group of the
//                    regex is replaced by the new version in that file (relative to the repo root). It keeps a
//                    constant that must equal <Version> in step, e.g. the host's Host.Version in Shared.fs.
//
// Usage:
//   ./publish.sh
//   ./publish.sh --dryrun
//   ./publish.sh flap --force --bump minor
// =================================================================================

#r "nuget: Flap.Console, 0.3.1"

open System
open System.IO
open System.Diagnostics
open System.Xml.Linq
open Flap.Console

let runProcess executable (arguments: string list) workingDirectory =
    let psi = ProcessStartInfo(executable)
    for arg in arguments do psi.ArgumentList.Add(arg)
    psi.RedirectStandardOutput <- true
    psi.RedirectStandardError <- true
    psi.UseShellExecute <- false
    psi.WorkingDirectory <- workingDirectory

    use p = Process.Start(psi)
    let output = p.StandardOutput.ReadToEnd()
    let error = p.StandardError.ReadToEnd()
    p.WaitForExit()

    if p.ExitCode <> 0 then
        failwithf "%s %s failed with exit code %d\nstdout:\n%s\nstderr:\n%s"
            executable (arguments |> String.concat " ") p.ExitCode output error

    output.Trim()

let args = fsi.CommandLineArgs |> Array.skip 1
let isDryRun = args |> Array.contains "--dryrun" || args |> Array.contains "--dry-run"
let isForce = args |> Array.contains "--force"

// Prompts draw on stderr. With no terminal to ask on (CI, a pipe) they fail rather than take a default,
// so a release is never decided by a guess.
let term = Terminal.stderr ()
let env = Ask.system () |> Ask.withNonInteractive NonInteractive.Fail

// The answer, or the reason and exit 1 when the prompt was cancelled (Escape, Ctrl+C) or could not ask.
let answer (result: Result<'a, PromptError>) : 'a =
    match result with
    | Ok value -> value
    | Error e ->
        eprintfn "%s" (Ask.describe e)
        exit 1

let promptYesNo (message: string) : bool =
    Ask.confirm env (Ask.Confirm.config message false) |> answer

/// Yes without asking in force mode.
let confirmOrForce (message: string) : bool = isForce || promptYesNo message

/// A panel on stderr, as wide as the terminal up to 100 columns.
let showPanel (title: string) (lines: string list) =
    let width = min 100 (term.Width())
    Panel.create (String.concat "\n" lines)
    |> Panel.title title
    |> Panel.expand
    |> fun p -> Panel.renderThemed term.Theme term.ColourLevel p width
    |> fun text -> term.Write(text + "\n")

let withSpinner (message: string) (work: unit -> unit) = Driver.run term Spinner.dots message work

let requireElement (parent: XElement) (name: XName) =
    match parent.Element(name) with
    | null -> failwithf "Missing <%s> element in %s" name.LocalName parent.Name.LocalName
    | element -> element

let allowDirty =
    if args |> Array.contains "--require-clean" then false
    else true

let tryArg name =
    args
    |> Array.tryFindIndex ((=) name)
    |> Option.bind (fun i -> args |> Array.tryItem (i + 1))

let getArg name =
    tryArg name |> Option.defaultWith (fun () -> failwithf "Missing required argument: %s" name)

// A usage error: the message and exit 1, without a stack trace.
let usageError (message: string) : 'a =
    eprintfn "%s" message
    exit 1

type Bump =
    | Major
    | Minor
    | Patch

// --bump is only meaningful with --force: reject it elsewhere rather than ignore it silently.
let forceBump =
    match tryArg "--bump" with
    | None when args |> Array.contains "--bump" -> usageError "--bump needs a value: major, minor or patch"
    | None -> None
    | Some _ when not isForce -> usageError "--bump only applies with --force (interactively you choose the bump)"
    | Some "major" -> Some Major
    | Some "minor" -> Some Minor
    | Some "patch" -> Some Patch
    | Some other -> usageError (sprintf "Invalid --bump '%s': use major, minor or patch" other)

let bumped (bump: Bump) (v: Version) : Version =
    match bump with
    | Major -> Version(v.Major + 1, 0, 0)
    | Minor -> Version(v.Major, v.Minor + 1, 0)
    | Patch -> Version(v.Major, v.Minor, v.Build + 1)

if isDryRun then
    printfn "=== DRY RUN MODE ==="
    printfn "No changes will be written to disk."
    printfn "===================="

let rootDir = __SOURCE_DIRECTORY__ |> Directory.GetParent
let rootPath = rootDir.FullName
let fsprojPath = Path.Combine(rootPath, getArg "--fsproj")
let changelogPath = Path.Combine(rootPath, getArg "--changelog")
let tagPrefix = getArg "--tag-prefix"
let solutionPath = Path.Combine(rootPath, getArg "--solution")

// Files that repeat the version (--sync-file / --sync-pattern, in pairs): the first capture group of the pattern is
// the version they hold.
let syncTargets =
    let values name =
        args
        |> Array.indexed
        |> Array.choose (fun (i, a) -> if a = name then Array.tryItem (i + 1) args else None)
        |> List.ofArray
    let files, patterns = values "--sync-file", values "--sync-pattern"
    if files.Length <> patterns.Length then failwith "--sync-file and --sync-pattern must be given in pairs"
    List.zip files patterns |> List.map (fun (f, p) -> Path.Combine(rootPath, f), Text.RegularExpressions.Regex(p))

let syncVersion (newVersion: string) =
    for path, regex in syncTargets do
        let text = File.ReadAllText path
        if not (regex.IsMatch text) then failwithf "Pattern %O does not match in %s" regex path
        let updated =
            regex.Replace(text, (fun (m: Text.RegularExpressions.Match) ->
                let g = m.Groups.[1]
                m.Value.Substring(0, g.Index - m.Index) + newVersion + m.Value.Substring(g.Index - m.Index + g.Length)), 1)
        File.WriteAllText(path, updated)

// Tests run on Microsoft.Testing.Platform (.NET 10, opted in through the "test" runner in
// global.json): the solution is passed with --solution, and --nologo is left out because it
// makes the test host report "Zero tests ran" (exit 5).
let testArguments = ["test"; "--solution"; solutionPath; "-c"; "Release"; "--no-build"]
let testCommandDisplay = sprintf "dotnet test --solution \"%s\" -c Release --no-build" solutionPath

printfn "Checking files..."
if not (File.Exists fsprojPath) then failwithf "Project file not found: %s" fsprojPath
if not (File.Exists changelogPath) then failwithf "Changelog not found: %s" changelogPath
if not (File.Exists solutionPath) then failwithf "Solution file not found: %s" solutionPath
for path, regex in syncTargets do
    if not (File.Exists path) then failwithf "Sync file not found: %s" path
    if not (regex.IsMatch(File.ReadAllText path)) then failwithf "Sync pattern %O does not match in %s" regex path

let gitStatus = runProcess "git" ["status"; "--porcelain"] rootPath
if gitStatus.Length > 0 && not allowDirty then
    failwith "Working tree is dirty. Commit or stash changes first, or rerun with --allow-dirty."

let projectDoc = XDocument.Load(fsprojPath)
let projectRoot =
    match projectDoc.Root with
    | null -> failwithf "Project XML is empty: %s" fsprojPath
    | root -> root
let ns = projectRoot.Name.Namespace
let propertyGroup =
    projectRoot.Elements(ns + "PropertyGroup")
    |> Seq.tryHead
    |> Option.defaultWith (fun () -> failwithf "No <PropertyGroup> found in %s" fsprojPath)
let versionElement = requireElement propertyGroup (ns + "Version")
let releaseNotesElement = requireElement propertyGroup (ns + "PackageReleaseNotes")

let versionString = versionElement.Value
let numericPart, currentSuffix =
    match versionString.IndexOf('-') with
    | -1 -> versionString, None
    | idx -> versionString.[..idx-1], Some versionString.[idx+1..]
let currentNumericVersion = Version.Parse(numericPart)
printfn "Current Version: %s" versionString

if isForce && currentSuffix.IsNone && forceBump.IsNone then
    usageError "--force on a stable version needs --bump major|minor|patch"

let changelogLines = File.ReadAllLines(changelogPath) |> Array.toList

let unreleasedHeaderIdx =
    changelogLines
    |> List.tryFindIndex (fun l -> l.StartsWith("## [Unreleased]"))

if unreleasedHeaderIdx.IsNone then failwith "Could not find '## [Unreleased]' in CHANGELOG.md"

let unreleasedIdx = unreleasedHeaderIdx.Value

let nextSectionIdx =
    changelogLines
    |> List.skip (unreleasedIdx + 1)
    |> List.tryFindIndex (fun l -> l.StartsWith("## [") && not (l.Contains("Unreleased")))
    |> Option.map (fun i -> i + unreleasedIdx + 1)
    |> Option.defaultValue changelogLines.Length

let unreleasedContent =
    changelogLines
    |> List.skip (unreleasedIdx + 1)
    |> List.take (nextSectionIdx - unreleasedIdx - 1)
    |> List.filter (fun l -> not (String.IsNullOrWhiteSpace(l)))

printfn ""
showPanel "Unreleased changes" (if unreleasedContent.IsEmpty then [ "(None)" ] else unreleasedContent)
printfn ""

let runReleaseBuild () =
    withSpinner "Release build" (fun () ->
        runProcess "dotnet" ["build"; solutionPath; "-c"; "Release"; "--nologo"; "--no-incremental"] rootPath |> ignore)

let runReleaseTests () =
    withSpinner "Release tests" (fun () -> runProcess "dotnet" testArguments rootPath |> ignore)

// ---------------------------------------------------------------------------
// Retag path — no unreleased changes
// ---------------------------------------------------------------------------

if unreleasedContent.IsEmpty then
    if isForce then
        eprintfn "Nothing to release: there are no unreleased changes. --force does not retag (that needs a typed confirmation); run without --force."
        exit 1

    let headInfo = runProcess "git" ["log"; "-1"; "--pretty=format:%h %s"] rootPath
    printfn "No unreleased changes found."
    printfn "Latest commit: %s" headInfo
    printfn ""

    if not (promptYesNo (sprintf "Do you want to retag this commit as %s%s?" tagPrefix versionString)) then
        printfn "Nothing to do."
        exit 0

    Ask.text
        env
        (Ask.Text.config (sprintf "Type the current version to confirm (%s)" versionString)
         |> Ask.Text.withParser (fun typed ->
             if typed.Trim() = versionString then Ok typed
             else Error (sprintf "expected '%s'" versionString)))
    |> answer
    |> ignore

    if isDryRun then
        printfn "[Dry Run] Would run: dotnet build \"%s\" -c Release --nologo --no-incremental" solutionPath
        printfn "[Dry Run] Would run: %s" testCommandDisplay
    else
        runReleaseBuild ()
        runReleaseTests ()

    let tagName = sprintf "%s%s" tagPrefix versionString
    printfn ""
    printfn "Warning: this will delete and recreate tag %s locally." tagName
    printfn "If you choose to push, it will force-push the tag to the remote,"
    printfn "overwriting any existing remote tag."
    printfn ""

    if isDryRun then
        printfn "[Dry Run] Git operations skipped. Would execute:"
        printfn "1. git tag -d %s  (if tag exists)" tagName
        printfn "2. git tag %s" tagName
        printfn "3. git push origin %s --force  (if push confirmed)" tagName
        exit 0

    let existingTag = runProcess "git" ["tag"; "-l"; tagName] rootPath
    if existingTag.Length > 0 then
        printfn "Deleting existing local tag %s..." tagName
        runProcess "git" ["tag"; "-d"; tagName] rootPath |> ignore

    printfn "Creating tag %s at HEAD..." tagName
    runProcess "git" ["tag"; tagName] rootPath |> ignore
    printfn "Tag %s created." tagName

    if promptYesNo (sprintf "Push tag %s to remote (force)?" tagName) then
        printfn "Force-pushing tag %s..." tagName
        try
            runProcess "git" ["push"; "origin"; tagName; "--force"] rootPath |> printfn "%s"
            printfn "Done!"
        with ex ->
            printfn "Error pushing tag: %s" ex.Message
    else
        printfn "Push skipped. Run: git push origin %s --force" tagName

    exit 0

// ---------------------------------------------------------------------------
// Normal release path — unreleased changes exist
// ---------------------------------------------------------------------------

if isDryRun then
    printfn "[Dry Run] Would run: dotnet build \"%s\" -c Release --nologo --no-incremental" solutionPath
    printfn "[Dry Run] Would run: %s" testCommandDisplay
else
    runReleaseBuild ()
    runReleaseTests ()

// What the next version is, relative to the current one.
type NextVersion =
    | Promote // 1.2.0-beta1 -> 1.2.0
    | SameVersion // 1.2.0-beta1 -> 1.2.0-beta2
    | BumpBy of Bump

/// The suffix with its trailing number incremented (beta1 -> beta2), if it ends in a number.
let nextSuffix (suffix: string) : string option =
    let m = Text.RegularExpressions.Regex.Match(suffix, @"^(.*?)(\d+)$")
    if m.Success then Some (m.Groups.[1].Value + string (Int64.Parse m.Groups.[2].Value + 1L)) else None

/// Ask for a prerelease suffix for `baseVersion`: no spaces or hyphens, and not the current version again.
let askSuffix (baseVersion: Version) : string =
    let parse (text: string) =
        let suffix = text.Trim()
        if suffix.Length = 0 || suffix.Contains(" ") || suffix.Contains("-") then
            Error "must be non-empty with no spaces or hyphens"
        elif sprintf "%O-%s" baseVersion suffix = versionString then
            Error "that is the current version"
        else
            Ok suffix

    let config = Ask.Text.config "Prerelease suffix (e.g. beta1, rc1)"
    let config =
        match currentSuffix |> Option.bind nextSuffix with
        | Some suggestion -> config |> Ask.Text.withDefault suggestion
        | None -> config

    Ask.text env (config |> Ask.Text.withParser parse) |> answer

let askNextVersion () : string =
    let choices =
        [ if currentSuffix.IsSome then
              yield Promote
              yield SameVersion
          yield BumpBy Major
          yield BumpBy Minor
          yield BumpBy Patch ]

    let label =
        function
        | Promote -> sprintf "Promote to stable (%s), no version bump" numericPart
        | SameVersion -> sprintf "New prerelease on the same version (%O-...)" currentNumericVersion
        | BumpBy bump ->
            let name = match bump with Major -> "Major" | Minor -> "Minor" | Patch -> "Patch"
            sprintf "%s (%O -> %O)" name currentNumericVersion (bumped bump currentNumericVersion)

    match Ask.select env (Ask.Select.config "Next version" label choices) |> answer with
    | Promote -> numericPart
    | SameVersion -> sprintf "%O-%s" currentNumericVersion (askSuffix currentNumericVersion)
    | BumpBy bump ->
        let baseVersion = bumped bump currentNumericVersion
        if promptYesNo "Is this a prerelease?" then sprintf "%O-%s" baseVersion (askSuffix baseVersion)
        else sprintf "%O" baseVersion

let newVersionString =
    if isForce then
        // Always stable. A prerelease without --bump is promoted as it is.
        match forceBump with
        | Some bump -> sprintf "%O" (bumped bump currentNumericVersion)
        | None -> numericPart
    else
        askNextVersion ()

printfn "New Version: %s" newVersionString

let isPrerelease = newVersionString.Contains('-')

// nuget.org rejects PackageReleaseNotes over 35000 characters, so keep whole lines under a
// budget and point at the changelog for the rest.
let capReleaseNotes (notes: string) =
    let limit = 30000
    if notes.Length <= limit then
        notes
    else
        let kept, _ =
            notes.Split('\n')
            |> Array.fold
                (fun (acc, used) line ->
                    if used + line.Length + 1 > limit then acc, limit + 1
                    else line :: acc, used + line.Length + 1)
                ([], 0)
        let trimmed = kept |> List.rev |> String.concat "\n"
        trimmed + "\n...and more: see the full CHANGELOG.md in the repository."

let releaseNotes =
    unreleasedContent
    |> List.filter (fun l -> l.Trim().StartsWith("-") || l.Trim().StartsWith("*"))
    |> List.map (fun l -> l.Trim().TrimStart('-', '*').Trim())
    |> String.concat "\n"
    |> capReleaseNotes

printfn "Updating fsproj..."
if isDryRun then
    printfn "\n[Dry Run] Would update fsproj:"
    printfn "  Version: %s" newVersionString
    printfn "  ReleaseNotes: %s" releaseNotes
else
    versionElement.Value <- newVersionString
    releaseNotesElement.Value <- releaseNotes
    projectDoc.Save(fsprojPath)
    syncVersion newVersionString

for path, regex in syncTargets do
    if isDryRun then printfn "[Dry Run] Would set the version in %s (pattern %O) to %s" path regex newVersionString

if isPrerelease then
    printfn "Prerelease detected — CHANGELOG.md left unchanged; entries remain under [Unreleased]."
else
    printfn "Updating CHANGELOG.md..."
    let today = DateTime.Now.ToString("yyyy-MM-dd")

    let preUnreleasedLines = changelogLines |> List.take unreleasedIdx
    let postUnreleasedLines = changelogLines |> List.skip (unreleasedIdx + 1)

    let newChangelogSection =
        [
            "## [Unreleased]"
            ""
            sprintf "## [%s] - %s" newVersionString today
        ]

    let newChangelogLines =
        preUnreleasedLines @
        newChangelogSection @
        postUnreleasedLines

    if isDryRun then
        printfn "\n[Dry Run] Would update CHANGELOG.md with new section:"
        newChangelogSection |> List.iter (fun l -> printfn "  %s" l)
    else
        File.WriteAllLines(changelogPath, newChangelogLines)

if isDryRun then
    printfn "[Dry Run] Would run: dotnet build \"%s\" -c Release --nologo --no-incremental" solutionPath
else
    printfn "Running final release build..."
    runReleaseBuild ()

let filesToStage =
    (if isPrerelease then [fsprojPath] else [fsprojPath; changelogPath])
    @ (syncTargets |> List.map fst)
let stagedFilesDisplay =
    filesToStage |> List.map (fun f -> sprintf "\"%s\"" (Path.GetRelativePath(rootPath, f))) |> String.concat " "

let gitCommands =
    [ sprintf "git add %s" stagedFilesDisplay
      sprintf "git commit -m \"release: prepare %s%s\"" tagPrefix newVersionString
      sprintf "git tag %s%s" tagPrefix newVersionString
      "git push origin main"
      sprintf "git push origin %s%s" tagPrefix newVersionString ]
    |> List.mapi (fun i c -> sprintf "%d. %s" (i + 1) c)

if isDryRun then
    printfn ""
    showPanel "[Dry Run] Git operations skipped. Would execute" gitCommands
    exit 0

printfn "\nFiles updated. Ready to commit."
showPanel "Git operations" gitCommands

if confirmOrForce "Proceed with git operations?" then
    printfn "Executing git add..."
    runProcess "git" ("add" :: filesToStage) rootPath |> ignore

    printfn "Executing git commit..."
    runProcess "git" ["commit"; "-m"; sprintf "release: prepare %s%s" tagPrefix newVersionString] rootPath |> ignore

    printfn "Executing git tag..."
    runProcess "git" ["tag"; sprintf "%s%s" tagPrefix newVersionString] rootPath |> ignore

    if confirmOrForce "Push to remote?" then
        printfn "Pushing main..."
        try
            runProcess "git" ["push"; "origin"; "main"] rootPath |> printfn "%s"
            printfn "Pushing tag..."
            runProcess "git" ["push"; "origin"; sprintf "%s%s" tagPrefix newVersionString] rootPath |> printfn "%s"
            printfn "Done!"
        with ex ->
            eprintfn "Error pushing: %s" ex.Message
            exit 1
    else
        printfn "Push skipped. Don't forget to push manually!"
else
    printfn "Git operations skipped."
