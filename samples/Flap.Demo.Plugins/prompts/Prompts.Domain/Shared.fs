namespace Prompts.Domain

type Role =
    | Developer
    | Designer
    | Operator
    | Manager

module Role =

    let all = [ Developer; Designer; Operator; Manager ]

    let name (r: Role) =
        match r with
        | Developer -> "developer"
        | Designer -> "designer"
        | Operator -> "operator"
        | Manager -> "manager"

    let names = all |> List.map name

    let tryParse (s: string) : Result<Role, string> =
        match all |> List.tryFind (fun r -> name r = s.Trim().ToLowerInvariant()) with
        | Some r -> Ok r
        | None -> Error("not a role (one of " + String.concat ", " names + ")")

/// What a prompt can end in without an answer. `Unavailable` is "nobody to ask and no safe default" (a secret
/// with no terminal); the text says what to do instead.
type Stop =
    | Cancelled
    | Unavailable of string

type TextQuestion =
    { Label: string
      Default: string option
      Validate: string -> Result<string, string> }

type SecretQuestion =
    { Label: string
      /// Ask twice.
      Confirm: bool
      Validate: string -> Result<string, string> }

/// A yes/no question shown as two labelled choices; `Yes` is the `true` answer.
type ToggleQuestion =
    { Label: string
      Yes: string
      No: string
      Default: bool }

type ChooseQuestion =
    { Label: string
      Options: string list
      Default: string }

type ChooseManyQuestion =
    { Label: string
      Options: string list
      Selected: string list }

/// A port: how the domain asks. The host decides whether that is a terminal prompt, a scripted test or nothing.
type Ask =
    { Text: TextQuestion -> Result<string, Stop>
      Secret: SecretQuestion -> Result<string, Stop>
      Confirm: string -> bool -> Result<bool, Stop>
      Toggle: ToggleQuestion -> Result<bool, Stop>
      Choose: ChooseQuestion -> Result<string, Stop>
      ChooseMany: ChooseManyQuestion -> Result<string list, Stop> }

/// A port: how the domain shows long-running work. `Start`/`Succeed` bracket a spinner, `Progress` moves a bar
/// (0.0 to 1.0) labelled by its first argument, `Wait` stands in for the work itself (milliseconds).
type Report =
    { Start: string -> unit
      Succeed: string -> unit
      Progress: string -> float -> unit
      Wait: int -> unit }

type DomainError =
    | Invalid of field: string * reason: string
    /// A value that must come from a person or the command line was missing and nobody could be asked.
    | InputNeeded of field: string * how: string
    | Declined
    | Stopped of Stop

/// Rules the slices share; the CLI passes them to its prompts as validators and the use cases apply them to
/// values that arrived as arguments.
module Rules =

    let name (s: string) : Result<string, string> =
        let t = s.Trim()
        if t.Length < 2 then Error "at least 2 characters"
        elif t.Length > 40 then Error "at most 40 characters"
        else Ok t

    let email (s: string) : Result<string, string> =
        let t = s.Trim()
        let at = t.IndexOf '@'

        if at < 1 || at = t.Length - 1 || t.IndexOf('@', at + 1) >= 0 || t.Contains " " then
            Error "not an email address (like ada@example.com)"
        elif not (t.Substring(at + 1).Contains ".") then
            Error "the domain needs a dot (like example.com)"
        else
            Ok t

    let password (s: string) : Result<string, string> =
        if s.Length < 8 then Error "at least 8 characters"
        elif not (s |> Seq.exists System.Char.IsDigit) then Error "needs at least one digit"
        else Ok s

    /// `Ada Lovelace` -> `ada.lovelace@example.com`.
    let suggestEmail (fullName: string) : string =
        let parts =
            fullName.Trim().ToLowerInvariant().Split([| ' ' |], System.StringSplitOptions.RemoveEmptyEntries)

        let local = if parts.Length = 0 then "user" else String.concat "." parts
        local + "@example.com"
