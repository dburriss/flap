open Flap
open Flap.Console

// Custom help renderers. `HELP_STYLE=markdown` prints help as Markdown, `HELP_STYLE=compact` as one line per
// argument; without it, Flap's own layout. A renderer is a pure function from a HelpPage (the help as data) to
// text, so it needs no reflection and runs under Native AOT.

/// Markdown: a heading per command, a list per section.
let markdown: HelpRenderer =
    fun _ page ->
        let arg (a: HelpArg) =
            let notes =
                (a.Default |> Option.map (fun d -> " (default `" + d + "`)") |> Option.toList)
                @ (a.Env |> Option.map (fun e -> " (env `" + e + "`)") |> Option.toList)
            "- `" + LabelPart.plain a.Label + "`: " + String.concat " " a.Paragraphs + String.concat "" notes
        let command (c: HelpCommand) = "- `" + c.Name + "`: " + defaultArg c.About ""
        [ yield "# " + page.Path
          yield! page.About |> Option.toList
          yield "Usage: `" + page.Usage.Text + "`"
          for g in page.Commands do
              yield "## " + g.Heading
              yield! g.Items |> List.map command
          for g in page.Args do
              yield "## " + g.Heading
              yield! g.Items |> List.map arg
          if not page.Examples.IsEmpty then
              yield "## Examples"
              yield! page.Examples |> List.map (fun (line, _) -> "    " + line) ]
        |> String.concat "\n"
        |> fun text -> text + "\n"

/// Compact: the names, then the first paragraph. It uses the theme it is given.
let compact: HelpRenderer =
    fun ctx page ->
        let first (paras: string list) =
            match paras with
            | p :: _ -> p
            | [] -> ""
        [ yield Style.render ctx.Theme.Header page.Path + " - " + defaultArg page.About ""
          for g in page.Commands do
              for c in g.Items do
                  yield "  " + Style.render ctx.Theme.Literal c.Name + "  " + defaultArg c.About ""
          for g in page.Args do
              for a in g.Items do
                  yield "  " + Style.render ctx.Theme.Literal (LabelPart.plain a.Label) + "  " + first a.Paragraphs ]
        |> String.concat "\n"
        |> fun text -> text + "\n"

let command =
    let build =
        Command.create "build"
        |> Command.about "Build the project"
        |> Command.arg (Arg.create "target" |> Arg.positional 1 |> Arg.help "What to build")
        |> Command.arg (Arg.create "release" |> Arg.long "release" |> Arg.flag |> Arg.help "Optimise")
    let app =
        Command.create "helpdemo"
        |> Command.version BuildInfo.Version
        |> Command.longVersion BuildInfo.LongVersion
        |> Command.propagateVersion
        |> Command.about "Custom help renderers"
        |> Command.example "helpdemo build --release" "A release build"
        |> Command.arg (Arg.create "config" |> Arg.short 'c' |> Arg.long "config" |> Arg.env "HELPDEMO_CONFIG" |> Arg.defaultValue "app.toml" |> Arg.help "Config file")
        |> Command.subcommand build
    match System.Environment.GetEnvironmentVariable "HELP_STYLE" with
    | "markdown" -> app |> App.ofCommand |> App.helpRenderer markdown
    | "compact" -> app |> App.ofCommand |> App.helpRenderer compact
    | _ -> app |> App.ofCommand

[<EntryPoint>]
let main argv =
    let m = App.parse (List.ofArray argv) command
    match Matches.subcommand m with
    | Some("build", b) -> System.Console.WriteLine("building " + defaultArg (Matches.tryString "target" b) "everything")
    | _ -> System.Console.WriteLine "nothing to do"
    0
