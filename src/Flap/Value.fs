namespace Flap

open System

/// Explicit value parsers (no reflection, so AOT/Fable safe).
module Value =
    let string (s: string) : Result<string, string> = Ok s

    let int (s: string) : Result<int, string> =
#if FABLE_COMPILER
        match Int32.TryParse s with
#else
        match Int32.TryParse(s, Globalization.NumberStyles.Integer, Globalization.CultureInfo.InvariantCulture) with
#endif
        | true, v -> Ok v
        | _ -> Error "not a valid integer"

    let int64 (s: string) : Result<int64, string> =
#if FABLE_COMPILER
        match Int64.TryParse s with
#else
        match Int64.TryParse(s, Globalization.NumberStyles.Integer, Globalization.CultureInfo.InvariantCulture) with
#endif
        | true, v -> Ok v
        | _ -> Error "not a valid integer"

    let float (s: string) : Result<float, string> =
#if FABLE_COMPILER
        match Double.TryParse s with
#else
        match Double.TryParse(s, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture) with
#endif
        | true, v -> Ok v
        | _ -> Error "not a valid number"

    let bool (s: string) : Result<bool, string> =
        match s.ToLowerInvariant() with
        | "true" | "yes" | "1" | "on" -> Ok true
        | "false" | "no" | "0" | "off" -> Ok false
        | _ -> Error "expected true or false"

    /// Map a string to one of the given cases.
    let oneOf (cases: (string * 'T) list) (s: string) : Result<'T, string> =
        match cases |> List.tryFind (fun (k, _) -> k = s) with
        | Some(_, v) -> Ok v
        | None -> Error("expected one of: " + (cases |> List.map fst |> String.concat ", "))

    // --- combinators: build your own parsers from the built-in ones ---
    // The parser comes last so they pipe: `Value.int |> Value.filter (fun n -> n > 0) "must be positive"`.
    // An error is only the reason (`must be positive`); `Arg.parser` adds `invalid value 'x' for '--port': `.

    /// Convert the parsed value. `Value.int |> Value.map (fun n -> n * 1000)`.
    let map (f: 'a -> 'b) (p: string -> Result<'a, string>) : string -> Result<'b, string> =
        fun s -> p s |> Result.map f

    /// Convert the parsed value with a function that can fail, with the reason as the error.
    let andThen (f: 'a -> Result<'b, string>) (p: string -> Result<'a, string>) : string -> Result<'b, string> =
        fun s -> p s |> Result.bind f

    /// Same as `andThen`.
    let bind (f: 'a -> Result<'b, string>) (p: string -> Result<'a, string>) : string -> Result<'b, string> =
        andThen f p

    /// Accept only values for which `pred` holds; otherwise fail with `message`.
    let filter (pred: 'a -> bool) (message: string) (p: string -> Result<'a, string>) : string -> Result<'a, string> =
        fun s ->
            match p s with
            | Ok v when not (pred v) -> Error message
            | r -> r

    /// Change the reason of a failure (`Value.int |> Value.mapError (fun _ -> "expected a whole number")`).
    let mapError (f: string -> string) (p: string -> Result<'a, string>) : string -> Result<'a, string> =
        fun s -> p s |> Result.mapError f
