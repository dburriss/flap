namespace Flap.Console

#if !FABLE_COMPILER
/// Thin .NET-only wrapper that reads the real console and environment. Not available under Fable.
module Terminal =

    let private env (name: string) =
        match System.Environment.GetEnvironmentVariable name with
        | null -> None
        | v -> Some v

    /// Whether stdout supports colour, from `Console.IsOutputRedirected`, `NO_COLOR` and `TERM`.
    let supportsColour () : bool =
        Capability.supportsColour (not System.Console.IsOutputRedirected) (env "NO_COLOR") (env "TERM")
#endif
