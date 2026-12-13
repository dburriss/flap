namespace Prompts.Cli

open Flap
open Flap.Console
open Prompts.Domain

/// Slice: `flap-demo-prompts wizard`, the onboarding wizard (also the default command).
module WizardCli =

    type Format =
        | Text
        | Json
        | Yaml

    let private formats = [ "text", Text; "json", Json; "yaml", Yaml ]

    // 1. The Flap setup: typed keys, so the handler reads values without string ids.
    let private name =
        Arg.create "name" |> Arg.short 'n' |> Arg.long "name" |> Arg.help "Full name (asked when missing)" |> Arg.typed Value.string

    let private email =
        Arg.create "email" |> Arg.long "email" |> Arg.help "Email address (asked when missing)" |> Arg.typed Value.string

    let private role =
        Arg.create "role"
        |> Arg.long "role"
        |> Arg.possibleValues Role.names
        |> Arg.help "Role (asked when missing)"
        |> Arg.typed Value.string

    let private feature =
        Arg.create "feature"
        |> Arg.long "feature"
        |> Arg.append
        |> Arg.possibleValues Onboard.allFeatures
        |> Arg.help "Feature to enable, repeatable (asked when none is given)"
        |> Arg.typed Value.string

    let private password =
        Arg.create "password"
        |> Arg.long "password"
        |> Arg.env "PROMPTS_PASSWORD"
        |> Arg.help "Password (asked, twice and hidden, when missing; there is no default)"
        |> Arg.typed Value.string

    let private output =
        Arg.create "output"
        |> Arg.short 'o'
        |> Arg.long "output"
        |> Arg.possibleValues (List.map fst formats)
        |> Arg.defaultValue "text"
        |> Arg.help "How to print the result"
        |> Arg.typed (Value.oneOf formats)

    let private yes = "yes"

    // 2. The mapper: what the handler got -> domain command. Pure, so it can be tested without running anything.
    let map (ctx: Context) : Onboard.Command =
        { Name = Context.tryGet name ctx
          Email = Context.tryGet email ctx
          Role = Context.tryGet role ctx
          Features = Context.getAll feature ctx
          Password = Context.tryGet password ctx
          Yes = Context.flag yes ctx }

    // Rendering. The data forms are built by hand (no reflection, no serializer), and only highlighted when
    // stdout is a coloured terminal: piped, they are plain text a script can parse.
    let private quote (s: string) : string =
        let sb = System.Text.StringBuilder("\"")

        for c in s do
            match c with
            | '"' -> sb.Append "\\\"" |> ignore
            | '\\' -> sb.Append "\\\\" |> ignore
            | c when c < ' ' -> sb.Append("\\u" + (int c).ToString("x4")) |> ignore
            | c -> sb.Append c |> ignore

        sb.Append('"').ToString()

    let json (a: Onboard.Account) : string =
        let features = a.Features |> List.map quote |> String.concat ", "

        "{\n  \"name\": " + quote a.Name + ",\n  \"email\": " + quote a.Email + ",\n  \"role\": " + quote (Role.name a.Role)
        + ",\n  \"workspace\": " + quote a.Workspace + ",\n  \"features\": [" + features + "],\n  \"passwordLength\": "
        + string a.PasswordLength + "\n}"

    let yaml (a: Onboard.Account) : string =
        let features = a.Features |> List.map (fun f -> "  - " + quote f) |> String.concat "\n"

        "name: " + quote a.Name + "\nemail: " + quote a.Email + "\nrole: " + Role.name a.Role + "\nworkspace: " + a.Workspace
        + "\nfeatures:\n" + features + "\npasswordLength: " + string a.PasswordLength

    let private summary (ctx: Context) (a: Onboard.Account) : string =
        let rows =
            [ "Name", a.Name
              "Email", a.Email
              "Role", Role.name a.Role
              "Workspace", a.Workspace
              "Features", String.concat ", " a.Features
              "Password", "set (" + string a.PasswordLength + " characters, not shown)" ]

        let body = rows |> List.map (fun (k, v) -> k.PadRight 10 + v) |> String.concat "\n"
        let panel = Panel.create body |> Panel.title "Account ready" |> Panel.border Border.rounded
        Panel.renderThemed ctx.Theme ctx.Look.Level panel 70

    let private render (ctx: Context) (a: Onboard.Account) : string =
        let coloured = ctx.Look.Level <> NoColour
        let paint (highlight: Theme -> ColourLevel -> string -> string) (text: string) = if coloured then highlight ctx.Theme ctx.Look.Level text else text

        match Context.get output ctx with
        | Text -> summary ctx a
        | Json -> paint JsonHighlight.renderThemed (json a)
        | Yaml -> paint YamlHighlight.renderThemed (yaml a)

    /// The wizard's options and handler, applied to a command. The root uses it too, so running the program
    /// with no subcommand is the wizard (`Command.defaultSubcommand` would do this, but `--flap-describe` and
    /// the generated docs cannot yet describe a command that has one).
    let configure (deps: Deps) (cmd: Command) : Command =
        cmd
        |> Command.argKey name
        |> Command.argKey email
        |> Command.argKey role
        |> Command.argKey feature
        |> Command.argKey password
        |> Command.argKey output
        |> Command.arg (Arg.create yes |> Arg.short 'y' |> Arg.long yes |> Arg.flag |> Arg.help "Do not ask: take every default (a password must be given)")
        |> Command.handlerResult (fun ctx ->
            Onboard.handle deps.Ask deps.Report (map ctx)
            |> Output.report ctx render)

    // 3. The command with its handler: run the domain use case and render the result. The ports are closed over.
    let command (deps: Deps) =
        Command.create "wizard"
        |> Command.about "Onboard a new account: text, secret, confirm, select and multi-select prompts, then a fake provisioning"
        |> configure deps
