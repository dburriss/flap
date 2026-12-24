#!/usr/bin/env -S dotnet fsi

// Asks which package to release with a Flap.Console select list and prints the choice on stdout.
// The prompt is drawn on stderr, so `package=$(dotnet fsi scripts/choose-package.fsx)` works.
// Used by publish.sh when no package is given.
#r "nuget: Flap.Console, 0.3.1"

open Flap.Console

let packages = [ "console"; "flap"; "testing"; "csharp"; "tui"; "cli"; "plugins-dotnet"; "demo" ]

let env = Ask.system () |> Ask.withNonInteractive NonInteractive.Fail

match Ask.select env (Ask.Select.config "Package to release" id packages) with
| Ok package -> printfn "%s" package
| Error e ->
    eprintfn "%s" (Ask.describe e)
    exit 1
