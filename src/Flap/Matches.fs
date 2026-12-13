namespace Flap

open System

[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Matches =

    let empty (name: string) =
        { CommandName = name; Values = Map.empty; Occurrences = Map.empty; Sources = Map.empty; Sub = None; External = []; Warnings = [] }

    /// True when the arg has a value / was supplied (including defaults).
    let contains (id: string) (m: Matches) = m.Values.ContainsKey id

    let getMany (id: string) (m: Matches) : string list =
        m.Values |> Map.tryFind id |> Option.defaultValue []

    /// Each appearance of the arg on the command line, in order, with where it was (`Occurrence`). Empty when the
    /// arg was not typed: values from the environment, config or defaults are not occurrences.
    let occurrenceList (id: string) (m: Matches) : Occurrence list =
        m.Occurrences |> Map.tryFind id |> Option.defaultValue []

    /// The values of each appearance of the arg, grouped: `-x a b -x c` gives `[ ["a"; "b"]; ["c"] ]`
    /// for `x` (with `Arg.append` and `Arg.numArgs 1 2`). `getMany` is still the flat list. Unlike `getMany`
    /// it shows what was typed, so with `ArgAction.Set` it keeps the values that a later appearance replaced.
    let occurrences (id: string) (m: Matches) : string list list =
        occurrenceList id m |> List.map (fun o -> o.Values)

    /// The index in the argument list (after `@file` expansion; a subcommand's words count from the start of the
    /// whole list) of the word each typed value came from, in command line order. For `-x a b -x c` that is
    /// `[1; 2; 4]`; for an attached value (`-xa`, `--x=a`) the index of that word. Empty when not typed.
    let indicesOf (id: string) (m: Matches) : int list =
        occurrenceList id m |> List.collect (fun o -> o.Indices)

    let tryString (id: string) (m: Matches) : string option =
        getMany id m |> List.tryLast

    /// Typed access using an explicit parser (see `Value`). Error if the value does not parse.
    let tryGetWith (parse: string -> Result<'T, string>) (id: string) (m: Matches) : Result<'T option, string> =
        match tryString id m with
        | None -> Ok None
        | Some s ->
            match parse s with
            | Ok v -> Ok(Some v)
            | Error e -> Error("invalid value '" + s + "' for '" + id + "': " + e)

    let getManyWith (parse: string -> Result<'T, string>) (id: string) (m: Matches) : Result<'T list, string> =
        let folder acc s =
            match acc, parse s with
            | Ok xs, Ok v -> Ok(v :: xs)
            | Error e, _ -> Error e
            | _, Error e -> Error("invalid value '" + s + "' for '" + id + "': " + e)
        getMany id m |> List.fold folder (Ok []) |> Result.map List.rev

    /// Optional typed access: Ok None if absent, Error if present but not parseable.
    let tryInt (id: string) (m: Matches) : Result<int option, string> = tryGetWith Value.int id m
    let tryBool (id: string) (m: Matches) : Result<bool option, string> = tryGetWith Value.bool id m
    let tryFloat (id: string) (m: Matches) : Result<float option, string> = tryGetWith Value.float id m

    /// Required typed access using an explicit parser. Error if absent or if the value does not parse.
    let getWith (parse: string -> Result<'T, string>) (id: string) (m: Matches) : Result<'T, string> =
        tryGetWith parse id m
        |> Result.bind (function
            | Some v -> Ok v
            | None -> Error("no value for argument '" + id + "'"))

    let getInt id m = getWith Value.int id m
    let getBool id m = getWith Value.bool id m
    let getFloat id m = getWith Value.float id m

    /// Value of a required/defaulted arg, by string id. Throws `Failure` if the arg has no value, which is a mistake in
    /// the app (the id is not one it defined, or the arg is optional and has no default): use `tryString` when the
    /// value may be absent. (Like clap's `get_one().unwrap()`.)
    let getString (id: string) (m: Matches) : string =
        match tryString id m with
        | Some s -> s
        | None -> failwith ("no value for argument '" + id + "'")

    /// Whether a flag (`SetTrue`/`SetFalse`) is on.
    let flag (id: string) (m: Matches) : bool =
        match tryString id m with
        | Some "true" -> true
        | _ -> false

    /// Occurrences of a `Count` flag.
    let count (id: string) (m: Matches) : int =
        match tryString id m with
        | Some s ->
            match Int32.TryParse s with
            | true, n -> n
            | _ -> 0
        | None -> 0

    // Values of a typed arg were checked by its parser during parsing, so a failure here means the
    // arg was added without its key (or the key reads another command's matches): a bug in the app.
    // That is why the `ArgKey` getters throw instead of returning a `Result`.
    let private parseKey (k: ArgKey<'T>) (s: string) : 'T =
        match k.Parse s with
        | Ok v -> v
        | Error e ->
            failwith (
                "invalid value '" + s + "' for argument '" + k.Arg.Id + "': " + e
                + " (was the arg added with Command.argKey?)"
            )

    /// Typed value of an arg, or `None` if absent. Its value was checked during parsing, so this throws `Failure` only
    /// for a mistake in the app: the arg was not added with `Command.argKey`, or `k` reads another command's matches.
    let tryGet (k: ArgKey<'T>) (m: Matches) : 'T option = tryString k.Arg.Id m |> Option.map (parseKey k)

    /// Typed value of a required/defaulted arg. Throws `Failure` if it has no value (an optional arg without a default:
    /// use `tryGet`) or, as for `tryGet`, when the key does not belong to these matches.
    let get (k: ArgKey<'T>) (m: Matches) : 'T =
        match tryGet k m with
        | Some v -> v
        | None -> failwith ("no value for argument '" + k.Arg.Id + "'")

    /// All typed values of an arg (`append`, `manyValues`, `numArgs`); empty if absent. Throws `Failure` only for the
    /// mistake in the app described at `tryGet`.
    let getAll (k: ArgKey<'T>) (m: Matches) : 'T list = getMany k.Arg.Id m |> List.map (parseKey k)

    let valueSource (id: string) (m: Matches) : ValueSource option = Map.tryFind id m.Sources

    /// Deprecated args, aliases, values and subcommands the command line used (see `Arg.deprecated`), in order, for
    /// this command and the subcommands below it; read it on the root `Matches`. `Command.parse` and `run` print them.
    let warnings (m: Matches) : Warning list = m.Warnings

    let subcommand (m: Matches) : (string * Matches) option = m.Sub

    /// Matches of a specific subcommand, if it was used.
    let trySubcommand (name: string) (m: Matches) : Matches option =
        match m.Sub with
        | Some(n, sm) when n = name -> Some sm
        | _ -> None

    /// Raw words passed to an external subcommand or a passthrough (`Matches.External`); empty for any other command.
    let externalArgs (m: Matches) : string list = m.External

/// Create and change a `HandlerError`.
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module HandlerError =

    /// An error with a message and exit code 1.
    let fail (message: string) : HandlerError = { Message = message; Tip = None; Code = 1 }

    /// Add a `tip:` line.
    let withTip (tip: string) (e: HandlerError) : HandlerError = { e with Tip = Some tip }

    /// Exit with this code instead of 1.
    let withCode (code: int) (e: HandlerError) : HandlerError = { e with Code = code }

/// Read the values a handler was given. Lookups start at the deepest matched command and go outwards, so the
/// value of a global arg is found whichever command it was defined on.
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Context =

    // The matches of the nearest command that has a value (or a default) for the arg.
    let private owner (id: string) (ctx: Context) : Matches option =
        ctx.Chain |> List.tryFind (Matches.contains id)

    let contains (id: string) (ctx: Context) : bool = (owner id ctx).IsSome

    /// The contract the host gave when it started this program as a plugin (`App.plugin`, `App.pluginAnyHost`): its
    /// name, the plugin name it resolved, its own path to call back and the contract version. `None` for a
    /// standalone program, and for a call that did not come through a run (`App.resolve`).
    let pluginHost (ctx: Context) : PluginHost option = ctx.PluginHost

    let tryString (id: string) (ctx: Context) : string option =
        owner id ctx |> Option.bind (Matches.tryString id)

    let getMany (id: string) (ctx: Context) : string list =
        owner id ctx |> Option.map (Matches.getMany id) |> Option.defaultValue []

    /// Value of a required or defaulted arg, by string id. Throws `Failure` if no command in the chain has a value, a
    /// mistake in the app like the one at `Matches.getString`; use `tryString` when it may be absent.
    let getString (id: string) (ctx: Context) : string =
        match tryString id ctx with
        | Some s -> s
        | None -> failwith ("no value for argument '" + id + "'")

    /// Whether a flag is on, on the nearest command that has it.
    let flag (id: string) (ctx: Context) : bool =
        match owner id ctx with
        | Some m -> Matches.flag id m
        | None -> false

    /// Occurrences of a `Count` flag.
    let count (id: string) (ctx: Context) : int =
        match owner id ctx with
        | Some m -> Matches.count id m
        | None -> 0

    /// Typed value of an arg (see `Arg.typed`), or `None` if absent. Throws `Failure` only for a mistake in the app
    /// (see `Matches.tryGet`).
    let tryGet (k: ArgKey<'T>) (ctx: Context) : 'T option =
        owner k.Arg.Id ctx |> Option.bind (Matches.tryGet k)

    /// Typed value of a required or defaulted arg. Throws `Failure` if it has no value or the key does not belong to
    /// the app's args, like `Matches.get`; use `tryGet` when it may be absent.
    let get (k: ArgKey<'T>) (ctx: Context) : 'T =
        match tryGet k ctx with
        | Some v -> v
        | None -> failwith ("no value for argument '" + k.Arg.Id + "'")

    /// All typed values of an arg; empty if absent. Throws `Failure` only for a mistake in the app (see `Matches.tryGet`).
    let getAll (k: ArgKey<'T>) (ctx: Context) : 'T list =
        match owner k.Arg.Id ctx with
        | Some m -> Matches.getAll k m
        | None -> []

    /// The `Matches` of the deepest command, for anything not covered here.
    let matches (ctx: Context) : Matches = ctx.Leaf

/// Show a `Warning`.
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Warning =

    /// `warning: argument '--old' is deprecated: use JSON; use '--new' instead` with the warning label from `m`
    /// (`warning:`) in the theme's `Warning` style (bold). The subject was worded when the warning was raised,
    /// with the command's own messages. The theme should already be converted to the terminal's colour level;
    /// `Theme.plain` gives plain text. No trailing newline.
    let renderMessages (m: Messages) (theme: Flap.Console.Theme) (w: Warning) : string =
        let label =
            Flap.Console.Style.render
                (if theme.Warning = Flap.Console.Style.empty then Flap.Console.Style.empty else Flap.Console.Style.bold theme.Warning)
                m.LabelWarning
        label + " " + m.WarnDeprecated w.Subject w.Deprecation.Message w.Deprecation.Replacement

    /// `renderMessages` with the English messages.
    let renderThemed (theme: Flap.Console.Theme) (w: Warning) : string = renderMessages Messages.english theme w

    /// `renderThemed` without colour.
    let render (w: Warning) : string = renderThemed Flap.Console.Theme.plain w
