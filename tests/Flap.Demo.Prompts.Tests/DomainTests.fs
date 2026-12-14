module Flap.Demo.Prompts.Tests.DomainTests

open Xunit
open Prompts.Domain

/// An `Ask` whose answers are scripted, in the order the use case asks. It records what it was asked.
type Script() =
    let asked = ResizeArray<string>()
    let texts = System.Collections.Generic.Queue<string>()
    let secrets = System.Collections.Generic.Queue<string>()
    let confirms = System.Collections.Generic.Queue<bool>()
    let toggles = System.Collections.Generic.Queue<bool>()
    let choices = System.Collections.Generic.Queue<string>()
    let manys = System.Collections.Generic.Queue<string list>()
    member _.Asked = List.ofSeq asked
    member s.Text(a: string) = texts.Enqueue a; s
    member s.Secret(a: string) = secrets.Enqueue a; s
    member s.Confirm(a: bool) = confirms.Enqueue a; s
    member s.Toggle(a: bool) = toggles.Enqueue a; s
    member s.Choose(a: string) = choices.Enqueue a; s
    member s.Many(a: string list) = manys.Enqueue a; s

    member _.Ask: Ask =
        let next (q: System.Collections.Generic.Queue<'a>) label =
            asked.Add label
            if q.Count = 0 then Error Cancelled else Ok(q.Dequeue())

        { Text = fun q -> next texts q.Label |> Result.bind (fun a -> q.Validate a |> Result.mapError Unavailable)
          Secret = fun q -> next secrets q.Label |> Result.bind (fun a -> q.Validate a |> Result.mapError Unavailable)
          Confirm = fun label _ -> next confirms label
          Toggle = fun q -> next toggles q.Label
          Choose = fun q -> next choices q.Label
          ChooseMany = fun q -> next manys q.Label }

/// A `Report` that records what happened; waiting costs nothing.
type Log() =
    let events = ResizeArray<string>()
    member _.Events = List.ofSeq events

    member _.Report: Report =
        { Start = fun l -> events.Add("start " + l)
          Succeed = fun m -> events.Add("ok " + m)
          Progress = fun l f -> events.Add("bar " + l + " " + string (System.Math.Round(f, 2)))
          Wait = ignore }

let private none: Onboard.Command =
    { Name = None
      Email = None
      Role = None
      Features = []
      Password = None
      Yes = false }

let private noAsk: Ask =
    let no _ = failwith "must not ask"
    { Text = no; Secret = no; Confirm = (fun _ _ -> no ()); Toggle = no; Choose = no; ChooseMany = no }

[<Fact>]
let ``the wizard asks for what is missing, in order, and provisions`` () =
    let s =
        Script().Text("Grace Hopper").Text("grace@navy.mil").Choose("operator").Many([ "alerts"; "exports" ]).Secret("cobol1959").Confirm(true)

    let log = Log()

    match Onboard.handle s.Ask log.Report none with
    | Ok a ->
        Assert.Equal<string list>([ "Full name"; "Email"; "Role"; "Features"; "Password" ], s.Asked |> List.take 5)
        Assert.Equal("grace@navy.mil", a.Email)
        Assert.Equal(Operator, a.Role)
        Assert.Equal(9, a.PasswordLength)
        Assert.Equal("grace-hopper-workspace", a.Workspace)
    | Error e -> failwithf "%A" e

    Assert.Equal<string list>(
        [ "start Creating account"
          "ok Created account for grace@navy.mil"
          "start Reserving grace-hopper-workspace"
          "ok Reserved grace-hopper-workspace"
          "bar Enabling features 0"
          "bar Enabling features 0.5"
          "bar Enabling features 1" ],
        log.Events
    )

[<Fact>]
let ``values from the command line are not asked`` () =
    let s = Script().Confirm(true)
    let log = Log()

    let cmd =
        { none with
            Name = Some "Alan Turing"
            Email = Some "alan@bletchley.uk"
            Role = Some "developer"
            Features = [ "dashboards" ]
            Password = Some "enigma1912" }

    let r = Onboard.handle s.Ask log.Report cmd
    Assert.True(Result.isOk r)
    Assert.Equal<string list>([ "Create alan@bletchley.uk as developer with 1 feature(s)?" ], s.Asked)

[<Fact>]
let ``a bad value from the command line is an error naming the field`` () =
    let r = Onboard.handle noAsk (Log().Report) { none with Name = Some "Ada"; Email = Some "nope" }
    Assert.Equal(Error(Invalid("email", "not an email address (like ada@example.com)")), r |> Result.map ignore)

[<Fact>]
let ``an unknown feature is rejected`` () =
    let r = Onboard.handle noAsk (Log().Report) { none with Name = Some "Ada"; Email = Some "a@b.co"; Role = Some "manager"; Features = [ "teleport" ] } |> Result.map ignore
    Assert.True(match r with Error(Invalid("feature", _)) -> true | _ -> false)

[<Fact>]
let ``yes takes every default and needs only a password`` () =
    let log = Log()
    let r = Onboard.handle noAsk log.Report { none with Yes = true; Password = Some "hunter22" }

    match r with
    | Ok a ->
        Assert.Equal("Ada Lovelace", a.Name)
        Assert.Equal("ada.lovelace@example.com", a.Email)
        Assert.Equal(Developer, a.Role)
        Assert.Equal<string list>([ "dashboards"; "alerts" ], a.Features)
    | Error e -> failwithf "%A" e

[<Fact>]
let ``yes without a password says how to give one`` () =
    let r = Onboard.handle noAsk (Log().Report) { none with Yes = true }
    Assert.Equal(Error(InputNeeded("password", Onboard.passwordHint)), r |> Result.map ignore)

[<Fact>]
let ``a secret nobody can be asked for is input needed`` () =
    let ask = { Script().Ask with Secret = fun _ -> Error(Unavailable "no terminal") }
    let r = Onboard.handle ask (Log().Report) { none with Name = Some "Ada"; Email = Some "a@b.co"; Role = Some "manager"; Features = [ "alerts" ] }
    Assert.Equal(Error(InputNeeded("password", Onboard.passwordHint)), r |> Result.map ignore)

[<Fact>]
let ``declining the confirmation provisions nothing`` () =
    let s = Script().Text("Ada Lovelace").Text("ada@x.io").Choose("designer").Many([]).Secret("abcdefg1").Confirm(false)
    let log = Log()
    let r = Onboard.handle s.Ask log.Report none
    Assert.Equal(Error Declined, r |> Result.map ignore)
    Assert.Empty log.Events

[<Fact>]
let ``cancelling a prompt stops the wizard`` () =
    let r = Onboard.handle (Script().Ask) (Log().Report) none
    Assert.Equal(Error(Stopped Cancelled), r |> Result.map ignore)

[<Theory>]
[<InlineData("", false)>]
[<InlineData("a", false)>]
[<InlineData("ab", true)>]
let ``names need two characters`` (input: string, ok: bool) =
    Assert.Equal(ok, Result.isOk (Rules.name input))

[<Theory>]
[<InlineData("ada@example.com", true)>]
[<InlineData("ada@example", false)>]
[<InlineData("@example.com", false)>]
[<InlineData("a b@example.com", false)>]
[<InlineData("a@@example.com", false)>]
let ``emails are checked`` (input: string, ok: bool) =
    Assert.Equal(ok, Result.isOk (Rules.email input))

[<Theory>]
[<InlineData("short1", false)>]
[<InlineData("longenoughbutnodigit", false)>]
[<InlineData("longenough1", true)>]
let ``passwords need length and a digit`` (input: string, ok: bool) =
    Assert.Equal(ok, Result.isOk (Rules.password input))

[<Fact>]
let ``ask one never prints a password`` () =
    let s = Script().Secret("sup3rsecret")

    Assert.Equal(Ok "11 characters", AskOne.handle s.Ask { Kind = AskOne.Password })

[<Fact>]
let ``ask one answers each kind`` () =
    let s = Script().Text("a@b.co").Confirm(false).Toggle(true).Choose("red").Many([ "red"; "blue" ])
    Assert.Equal(Ok "a@b.co", AskOne.handle s.Ask { Kind = AskOne.Text })
    Assert.Equal(Ok "no", AskOne.handle s.Ask { Kind = AskOne.Confirm })
    Assert.Equal(Ok "delete", AskOne.handle s.Ask { Kind = AskOne.Toggle })
    Assert.Equal(Ok "red", AskOne.handle s.Ask { Kind = AskOne.Select })
    Assert.Equal(Ok "red, blue", AskOne.handle s.Ask { Kind = AskOne.MultiSelect })
