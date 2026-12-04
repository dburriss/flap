module Flap.Console.Tests.PasswordPromptTests

open Xunit
open Flap.Console
open Flap.Console.Tests.PromptTests

let token = Ask.Password.config "Token"

[<Fact>]
let ``the secret is returned and never written to the screen`` () =
    let env, out = keysEnv (typed "s3cret" @ [ Key.Enter ])
    Assert.Equal(Ok "s3cret", Ask.password env token)
    Assert.DoesNotContain("s3cret", out ())
    Assert.Contains("? Token › ••••••", out ())

[<Fact>]
let ``the collapsed line hides the length too`` () =
    let env, out = keysEnv (typed "ab" @ [ Key.Enter ])
    Ask.password env token |> ignore
    Assert.EndsWith(collapse + "✔ Token › ********\n", out ())

[<Fact>]
let ``the mask can be changed or turned off`` () =
    let env, out = keysEnv (typed "abc" @ [ Key.Enter ])
    Ask.password env (token |> Ask.Password.withMask '*') |> ignore
    Assert.Contains("? Token › ***", out ())

    let env2, out2 = keysEnv (typed "abc" @ [ Key.Enter ])
    Ask.password env2 (token |> Ask.Password.silent) |> ignore
    Assert.DoesNotContain("•", out2 ())
    Assert.DoesNotContain("*", (out2 ()).Replace("********", ""))
    Assert.Contains("? Token › " + collapse, out2 ())

[<Fact>]
let ``backspace and ctrl+u edit`` () =
    let env, _ = keysEnv (typed "abx" @ [ Key.Backspace ] @ typed "c" @ [ Key.Ctrl 'u' ] @ typed "pw" @ [ Key.Enter ])
    Assert.Equal(Ok "pw", Ask.password env token)

[<Fact>]
let ``confirmation asks again and returns when both match`` () =
    let cfg = token |> Ask.Password.withConfirm
    let env, out = keysEnv (typed "abc" @ [ Key.Enter ] @ typed "abc" @ [ Key.Enter ])
    Assert.Equal(Ok "abc", Ask.password env cfg)
    Assert.Contains("? Token (again) › ", out ())
    Assert.EndsWith("✔ Token › ********\n", out ())

[<Fact>]
let ``a mismatch shows an error and starts over`` () =
    let cfg = token |> Ask.Password.withConfirm
    let keys = typed "abc" @ [ Key.Enter ] @ typed "abd" @ [ Key.Enter ] @ typed "zzz" @ [ Key.Enter ] @ typed "zzz" @ [ Key.Enter ]
    let env, out = keysEnv keys
    Assert.Equal(Ok "zzz", Ask.password env cfg)
    Assert.Contains("✘ the values do not match, try again", out ())

[<Fact>]
let ``the confirmation question can be reworded`` () =
    let cfg = token |> Ask.Password.withConfirmMessage "Repeat it"
    let env, out = keysEnv (typed "a" @ [ Key.Enter ] @ typed "a" @ [ Key.Enter ])
    Ask.password env cfg |> ignore
    Assert.Contains("? Repeat it › ", out ())

[<Fact>]
let ``validation rejects a weak secret, clears it and asks again`` () =
    let cfg =
        token
        |> Ask.Password.withValidation (fun s -> if s.Length < 4 then Error "at least 4 characters" else Ok s)

    let env, out = keysEnv (typed "ab" @ [ Key.Enter ] @ typed "abcd" @ [ Key.Enter ])
    Assert.Equal(Ok "abcd", Ask.password env cfg)
    Assert.Contains("✘ at least 4 characters", out ())

[<Fact>]
let ``the state machine clears the buffer on an error`` () =
    let cfg = token |> Ask.Password.withValidation (fun _ -> Error "no")

    match Ask.Password.update cfg Key.Enter { Ask.Password.init with Buffer = "x" } with
    | PromptStep.Continue s ->
        Assert.Equal("", s.Buffer)
        Assert.Equal(Some "no", s.Error)
    | _ -> failwith "expected Continue"

[<Fact>]
let ``cancelling at the confirmation cancels the whole prompt`` () =
    let env, out = keysEnv (typed "abc" @ [ Key.Enter; Key.Escape ])
    Assert.Equal(Error PromptError.Cancelled, Ask.password env (token |> Ask.Password.withConfirm))
    Assert.EndsWith("✘ Token · cancelled\n", out ())

[<Fact>]
let ``ctrl+c cancels`` () =
    let env, _ = keysEnv [ Key.Ctrl 'c' ]
    Assert.Equal(Error PromptError.Cancelled, Ask.password env token)

[<Fact>]
let ``a secret is never defaulted without a terminal`` () =
    let env, out = envWith false [] []

    match Ask.password env token with
    | Error(PromptError.NotInteractive m) ->
        Assert.Contains("Token", m)
        Assert.Contains("never taken from a default", m)
    | _ -> failwith "expected NotInteractive"

    Assert.Equal("", out ())

[<Fact>]
let ``Ask on a pipe reads the secret and its confirmation from two lines`` () =
    let env, _ = envWith false [] [ "abc"; "abc" ]
    let env = env |> Ask.withNonInteractive NonInteractive.Ask
    Assert.Equal(Ok "abc", Ask.password env (token |> Ask.Password.withConfirm))

[<Fact>]
let ``Ask on a pipe starts over after a mismatch`` () =
    let env, out = envWith false [] [ "a"; "b"; "c"; "c" ]
    let env = env |> Ask.withNonInteractive NonInteractive.Ask
    Assert.Equal(Ok "c", Ask.password env (token |> Ask.Password.withConfirm))
    Assert.Contains("the values do not match", out ())

[<Fact>]
let ``Ask on a pipe does not append a retried line to the earlier one`` () =
    let env, _ = envWith false [] [ "abc"; "7" ]
    let env = env |> Ask.withNonInteractive NonInteractive.Ask
    Assert.Equal(Ok 7, Ask.text env (Ask.Text.config "Port" |> Ask.Text.withParser asInt))
