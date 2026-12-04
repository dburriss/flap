# Flap.Prompts sample

`prompts`: "pass `--name` or answer the prompt". Each value comes from the command line when it is given and from a `Flap.Console` prompt (text, a filterable select, a multi-select and a hidden password asked twice, and a confirm, drawn on stderr) when it is not, so stdout carries only the result.

```
dotnet run --project samples/Flap.Prompts                    # asks for everything
dotnet run --project samples/Flap.Prompts -- --name Devon    # asks for the rest
dotnet run --project samples/Flap.Prompts -- -n Devon --port 80 --region us-east-1 --feature auth --token s3cret --yes   # asks nothing
echo | dotnet run --project samples/Flap.Prompts             # no terminal: defaults
dotnet run --project samples/Flap.Prompts -- --no-input      # never ask: fail where a value is missing
CI=true dotnet run --project samples/Flap.Prompts            # CI: defaults; the token, which has none, fails
PROMPTS_TOKEN=abcdef dotnet run --project samples/Flap.Prompts   # the token from the environment
dotnet run --project samples/Flap.Prompts -- --notes         # also opens $VISUAL / $EDITOR for release notes
dotnet publish samples/Flap.Prompts -c Release -r osx-arm64   # Native AOT
```

See [Prompts](../../docs/how-to/prompts.md).
