namespace Prompts.Domain

/// Slice: the onboarding wizard. Asks for what was not given, checks every answer, confirms, then provisions.
module Onboard =

    /// What the command line already said. `Yes` takes every default instead of asking.
    type Command =
        { Name: string option
          Email: string option
          Role: string option
          Features: string list
          Password: string option
          Yes: bool }

    type Account =
        { Name: string
          Email: string
          Role: Role
          Features: string list
          PasswordLength: int
          Workspace: string }

    let defaultName = "Ada Lovelace"
    let defaultRole = Developer
    let allFeatures = [ "dashboards"; "alerts"; "audit-log"; "api-access"; "exports" ]
    let defaultFeatures = [ "dashboards"; "alerts" ]

    let private ( >>= ) r f = Result.bind f r
    let private stopped r = r |> Result.mapError Stopped
    let private invalid field r = r |> Result.mapError (fun reason -> Invalid(field, reason))

    // A value from the command line is validated like a typed one; otherwise ask, or take the default with --yes.
    let private resolve (given: string option) (rule: string -> Result<string, string>) field (orElse: unit -> Result<string, DomainError>) =
        match given with
        | Some v -> rule v |> invalid field
        | None -> orElse ()

    let private pickName (ask: Ask) (cmd: Command) =
        resolve cmd.Name Rules.name "name" (fun () ->
            if cmd.Yes then
                Ok defaultName
            else
                ask.Text { Label = "Full name"; Default = Some defaultName; Validate = Rules.name } |> stopped)

    let private pickEmail (ask: Ask) (cmd: Command) (name: string) =
        resolve cmd.Email Rules.email "email" (fun () ->
            let suggestion = Rules.suggestEmail name

            if cmd.Yes then
                Ok suggestion
            else
                ask.Text { Label = "Email"; Default = Some suggestion; Validate = Rules.email } |> stopped)

    let private pickRole (ask: Ask) (cmd: Command) =
        match cmd.Role with
        | Some r -> Role.tryParse r |> invalid "role"
        | None when cmd.Yes -> Ok defaultRole
        | None ->
            ask.Choose { Label = "Role"; Options = Role.names; Default = Role.name defaultRole }
            |> stopped
            >>= fun r -> Role.tryParse r |> invalid "role"

    let private pickFeatures (ask: Ask) (cmd: Command) =
        match cmd.Features with
        | [] when cmd.Yes -> Ok defaultFeatures
        | [] -> ask.ChooseMany { Label = "Features"; Options = allFeatures; Selected = defaultFeatures } |> stopped
        | given ->
            match given |> List.tryFind (fun f -> not (List.contains f allFeatures)) with
            | Some bad -> Error(Invalid("feature", "'" + bad + "' is not one of " + String.concat ", " allFeatures))
            | None -> Ok(allFeatures |> List.filter (fun f -> List.contains f given))

    let passwordHint = "pass --password or set PROMPTS_PASSWORD"

    // A secret has no default. With no way to ask, say how to pass it rather than guess.
    let private pickPassword (ask: Ask) (cmd: Command) =
        match cmd.Password with
        | Some p -> Rules.password p |> invalid "password"
        | None when cmd.Yes -> Error(InputNeeded("password", passwordHint))
        | None ->
            match ask.Secret { Label = "Password"; Confirm = true; Validate = Rules.password } with
            | Error(Unavailable _) -> Error(InputNeeded("password", passwordHint))
            | r -> stopped r

    let workspaceOf (name: string) : string =
        let slug =
            name.ToLowerInvariant()
            |> Seq.map (fun c -> if System.Char.IsLetterOrDigit c then c else '-')
            |> Seq.toArray
            |> System.String
            |> fun s -> s.Trim('-')

        slug + "-workspace"

    /// The fake provisioning: a spinner for the account, a bar across the chosen features.
    let private runProvisioning (report: Report) (a: Account) : unit =
        report.Start "Creating account"
        report.Wait 700
        report.Succeed("Created account for " + a.Email)

        report.Start("Reserving " + a.Workspace)
        report.Wait 600
        report.Succeed("Reserved " + a.Workspace)

        let total = List.length a.Features

        if total > 0 then
            report.Progress "Enabling features" 0.0

            a.Features
            |> List.iteri (fun i _ ->
                report.Wait 450
                report.Progress "Enabling features" (float (i + 1) / float total))

    let handle (ask: Ask) (report: Report) (cmd: Command) : Result<Account, DomainError> =
        pickName ask cmd
        >>= fun name ->
            pickEmail ask cmd name
            >>= fun email ->
                pickRole ask cmd
                >>= fun role ->
                    pickFeatures ask cmd
                    >>= fun features ->
                        pickPassword ask cmd
                        >>= fun password ->
                            let account =
                                { Name = name
                                  Email = email
                                  Role = role
                                  Features = features
                                  PasswordLength = password.Length
                                  Workspace = workspaceOf name }

                            let go =
                                if cmd.Yes then
                                    Ok true
                                else
                                    ask.Confirm
                                        ("Create " + email + " as " + Role.name role + " with " + string features.Length + " feature(s)?")
                                        true
                                    |> stopped

                            go
                            >>= fun ok ->
                                if not ok then
                                    Error Declined
                                else
                                    runProvisioning report account
                                    Ok account
