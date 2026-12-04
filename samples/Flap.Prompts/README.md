# Flap.Prompts sample

`prompts`: "pass `--name` or answer the prompt". Each value comes from the command line when it is given and from a `Flap.Console` prompt (drawn on stderr) when it is not, so stdout carries only the result.

```
dotnet run --project samples/Flap.Prompts                    # asks for everything
dotnet run --project samples/Flap.Prompts -- --name Devon    # asks for the rest
dotnet run --project samples/Flap.Prompts -- -n Devon --port 80 --yes   # asks nothing
echo | dotnet run --project samples/Flap.Prompts             # no terminal: defaults
dotnet run --project samples/Flap.Prompts -- --no-input      # never ask: fail where a value is missing
CI=true dotnet run --project samples/Flap.Prompts            # CI: defaults
dotnet publish samples/Flap.Prompts -c Release -r osx-arm64   # Native AOT
```

See [Prompts](../../docs/how-to/prompts.md).
