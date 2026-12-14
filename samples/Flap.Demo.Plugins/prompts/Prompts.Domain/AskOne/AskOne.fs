namespace Prompts.Domain

/// Slice: one prompt on its own, to see how it behaves.
module AskOne =

    type Kind =
        | Text
        | Password
        | Confirm
        | Toggle
        | Select
        | MultiSelect

    let kinds =
        [ "text", Text; "password", Password; "confirm", Confirm; "toggle", Toggle; "select", Select; "multiselect", MultiSelect ]

    let names = kinds |> List.map fst

    type Command = { Kind: Kind }

    let private stopped r = r |> Result.mapError Stopped

    let private colours = [ "red"; "orange"; "yellow"; "green"; "teal"; "blue"; "indigo"; "violet" ]

    /// The answer as the text to print. A password is never printed: only how long it was.
    let handle (ask: Ask) (cmd: Command) : Result<string, DomainError> =
        match cmd.Kind with
        | Text ->
            ask.Text { Label = "Email"; Default = None; Validate = Rules.email } |> stopped
        | Password ->
            ask.Secret { Label = "Password"; Confirm = true; Validate = Rules.password }
            |> Result.map (fun p -> string p.Length + " characters")
            |> Result.mapError (fun e ->
                match e with
                | Unavailable _ -> InputNeeded("password", Onboard.passwordHint)
                | other -> Stopped other)
        | Confirm -> ask.Confirm "Do you like prompts?" true |> stopped |> Result.map (fun b -> if b then "yes" else "no")
        | Toggle ->
            ask.Toggle { Label = "Delete the demo account?"; Yes = "Delete"; No = "Keep"; Default = false }
            |> stopped
            |> Result.map (fun b -> if b then "delete" else "keep")
        | Select -> ask.Choose { Label = "Favourite colour"; Options = colours; Default = "blue" } |> stopped
        | MultiSelect ->
            ask.ChooseMany { Label = "Colours you can live with"; Options = colours; Selected = [ "green"; "blue" ] }
            |> stopped
            |> Result.map (String.concat ", ")
