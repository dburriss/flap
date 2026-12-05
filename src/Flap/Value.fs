namespace Flap

open System

/// How the single-letter size suffixes (`512k`) of `Value.sizeWith` count.
type SizeBase =
    /// `k`, `m`, `g`, `t`, `p` are powers of 1024 (like `curl`, `ls -h` and `java -Xmx`).
    | Binary
    /// `k`, `m`, `g`, `t`, `p` are powers of 1000.
    | Si

/// A way to ask whether a path exists, passed to `Value.existingFile` and friends. Parsing stays pure for the
/// lookup it is given, like the environment lookup of `Command.tryParseWith`: tests pass a fake, and the real
/// one (`FileSystem.system`, .NET only) is only created at the edge of the program. Under Fable, supply your own.
type FileSystem =
    { /// Whether a file exists at the path.
      FileExists: string -> bool
      /// Whether a directory exists at the path.
      DirectoryExists: string -> bool }

/// Builders for `FileSystem`.
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module FileSystem =
    /// A lookup from two functions.
    let create (fileExists: string -> bool) (directoryExists: string -> bool) : FileSystem =
        { FileExists = fileExists; DirectoryExists = directoryExists }

#if !FABLE_COMPILER
    /// The real file system (.NET only). Relative paths are relative to the current directory.
    let system : FileSystem =
        { FileExists = IO.File.Exists; DirectoryExists = IO.Directory.Exists }
#endif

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

    /// Wrap a parser with a default value name and completion hint, for `Arg.typedWith` / `Arg.parserWith`.
    let describe (name: string) (hint: ValueHint option) (p: string -> Result<'T, string>) : ValueParser<'T> =
        { Run = p; DefaultName = Some name; DefaultHint = hint; ReadsStdin = false }

    // --- shared scanning helpers (ASCII only and culture free, so .NET and Fable agree) ---

    let private isDigit (c: char) = c >= '0' && c <= '9'
    let private isLetter (c: char) = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')
    let private digitValue (c: char) = Operators.int c - Operators.int '0'

    let private scanWhile (pred: char -> bool) (s: string) (start: int) : int =
        let mutable j = start
        while j < s.Length && pred s.[j] do
            j <- j + 1
        j

    let private allDigits (s: string) = s.Length > 0 && (scanWhile isDigit s 0) = s.Length

    /// The digits as a non-negative int64, or `None` on overflow.
    let private whole (digits: string) : int64 option =
        let mutable acc = 0L
        let mutable ok = true
        for c in digits do
            let d = Operators.int64 (digitValue c)
            if ok then
                if acc > (Int64.MaxValue - d) / 10L then ok <- false else acc <- acc * 10L + d
        if ok then Some acc else None

    // --- numbers ---

    let uint (s: string) : Result<uint32, string> =
        if not (allDigits s) then
            Error "not a valid unsigned integer"
        else
#if FABLE_COMPILER
            match UInt32.TryParse s with
#else
            match UInt32.TryParse(s, Globalization.NumberStyles.None, Globalization.CultureInfo.InvariantCulture) with
#endif
            | true, v -> Ok v
            | _ -> Error "not a valid unsigned integer"

    let uint64 (s: string) : Result<uint64, string> =
        if not (allDigits s) then
            Error "not a valid unsigned integer"
        else
#if FABLE_COMPILER
            match UInt64.TryParse s with
#else
            match UInt64.TryParse(s, Globalization.NumberStyles.None, Globalization.CultureInfo.InvariantCulture) with
#endif
            | true, v -> Ok v
            | _ -> Error "not a valid unsigned integer"

    /// A decimal number: optional sign, digits and a `.` fraction, whatever the culture (no exponent, no grouping).
    let decimal (s: string) : Result<decimal, string> =
        let start = if s.Length > 0 && (s.[0] = '-' || s.[0] = '+') then 1 else 0
        let j = scanWhile isDigit s start
        let k = if j > start && j < s.Length && s.[j] = '.' then scanWhile isDigit s (j + 1) else j
        let shaped = j > start && k = s.Length && (j = k || k > j + 1)
        if not shaped then
            Error "not a valid decimal number"
        else
#if FABLE_COMPILER
            match Decimal.TryParse s with
#else
            match
                Decimal.TryParse(
                    s,
                    Globalization.NumberStyles.AllowLeadingSign ||| Globalization.NumberStyles.AllowDecimalPoint,
                    Globalization.CultureInfo.InvariantCulture
                )
            with
#endif
            | true, v -> Ok v
            | _ -> Error "not a valid decimal number"

    /// Accept only values from `lo` to `hi`, both included. Works with any parser of a comparable value:
    /// `Value.int |> Value.range 1 65535`.
    let range (lo: 'T) (hi: 'T) (p: string -> Result<'T, string>) : string -> Result<'T, string> =
        p |> filter (fun v -> v >= lo && v <= hi) ("must be between " + Operators.string lo + " and " + Operators.string hi)

    /// Accept only values of at least `lo`.
    let atLeast (lo: 'T) (p: string -> Result<'T, string>) : string -> Result<'T, string> =
        p |> filter (fun v -> v >= lo) ("must be at least " + Operators.string lo)

    /// Accept only values of at most `hi`.
    let atMost (hi: 'T) (p: string -> Result<'T, string>) : string -> Result<'T, string> =
        p |> filter (fun v -> v <= hi) ("must be at most " + Operators.string hi)

    // --- IP addresses ---

    /// An IPv4 address in dotted-quad form (`192.168.0.1`) as its four bytes. Strict: exactly four decimal parts of
    /// 0 to 255, no sign, no spaces, and no leading zeros (`010` is ambiguous: some tools read it as octal), so
    /// `127.1` and `0x7f.0.0.1` are rejected. Hand-written, so it is culture-invariant and works under Fable.
    let ipv4 (s: string) : Result<byte[], string> =
        let message = "not a valid IPv4 address (expected four numbers from 0 to 255, like 192.168.0.1)"
        let parts = s.Split '.'
        let validPart (p: string) =
            p.Length >= 1 && p.Length <= 3 && allDigits p && (p.Length = 1 || p.[0] <> '0') && Operators.int p <= 255
        if parts.Length = 4 && parts |> Array.forall validPart then
            Ok(parts |> Array.map (fun p -> byte (Operators.int p)))
        else
            Error message

    /// The dotted-quad text of four bytes, the inverse of `ipv4`.
    let formatIpv4 (bytes: byte[]) : string =
        bytes |> Array.map (fun b -> Operators.string (Operators.int b)) |> String.concat "."

    // --- Guid and Uri ---

    /// A GUID in its canonical form, `8-4-4-4-12` hex digits.
    let guid (s: string) : Result<Guid, string> =
        let isHex (c: char) = isDigit c || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')
        let shaped =
            s.Length = 36
            && s |> Seq.mapi (fun i c -> if i = 8 || i = 13 || i = 18 || i = 23 then c = '-' else isHex c) |> Seq.forall id
        if not shaped then
            Error "not a valid GUID (expected 8-4-4-4-12 hex digits)"
        else
            match Guid.TryParse s with
            | true, g -> Ok g
            | _ -> Error "not a valid GUID (expected 8-4-4-4-12 hex digits)"

    /// An absolute URI with a scheme of two or more letters (`https://example.com/x`, `mailto:a@b.c`).
    /// A file path is not a URI.
    let uri (s: string) : Result<Uri, string> =
        let n = scanWhile (fun c -> isLetter c || isDigit c || c = '+' || c = '-' || c = '.') s 0
        let shaped = s.Length > 0 && isLetter s.[0] && n >= 2 && n < s.Length && s.[n] = ':'
        if not shaped then
            Error "not a valid absolute URI (expected scheme:..., e.g. https://example.com)"
        else
            match Uri.TryCreate(s, UriKind.Absolute) with
            | true, u -> Ok u
            | _ -> Error "not a valid absolute URI (expected scheme:..., e.g. https://example.com)"

    /// An absolute URI whose scheme is one of `schemes` (compared ignoring case).
    let uriWithSchemes (schemes: string list) (p: string -> Result<Uri, string>) : string -> Result<Uri, string> =
        let allowed = schemes |> List.map (fun x -> x.ToLowerInvariant())
        p
        |> andThen (fun u ->
            let sc = u.Scheme.ToLowerInvariant()
            if List.contains sc allowed then
                Ok u
            else
                Error("scheme '" + sc + "' not allowed (expected one of: " + String.concat ", " allowed + ")"))

    // --- durations ---

    let private ticksPerSecond = 10000000L

    /// Add the ticks of `n.frac` times `mult` ticks, exact for `mult` ticks (the fraction is cut at a tick).
    let private scaled (wholeDigits: string) (frac: string) (mult: int64) : int64 option =
        match whole wholeDigits with
        | None -> None
        | Some w when w > Int64.MaxValue / mult -> None
        | Some w ->
            let mutable m = mult
            let mutable t = 0L
            for c in frac do
                m <- m / 10L
                t <- t + Operators.int64 (digitValue c) * m
            let total = w * mult
            if total > Int64.MaxValue - t then None else Some(total + t)

    let private durationHelp = "expected a duration such as 5s, 250ms, 1h30m or 2d"

    let private unitTicks (u: string) : (int * int64) option =
        match u with
        | "d" -> Some(0, 864000000000L)
        | "h" -> Some(1, 36000000000L)
        | "m" -> Some(2, 600000000L)
        | "s" -> Some(3, ticksPerSecond)
        | "ms" -> Some(4, 10000L)
        | _ -> None

    let private durationTicks (s: string) : Result<int64, string> =
        let rec go (i: int) (total: int64) (lastRank: int) : Result<int64, string> =
            if i >= s.Length then
                Ok total
            else
                let j = scanWhile isDigit s i
                if j = i then
                    Error("not a valid duration (" + durationHelp + ")")
                else
                    let wholeText = s.Substring(i, j - i)
                    let k = if j < s.Length && s.[j] = '.' then scanWhile isDigit s (j + 1) else j
                    if k = j + 1 then
                        Error("not a valid duration (" + durationHelp + ")")
                    else
                        let frac = if k > j then s.Substring(j + 1, k - j - 1) else ""
                        let u = scanWhile isLetter s k
                        if u = k then
                            Error "missing unit (use d, h, m, s or ms, e.g. 5s)"
                        else
                            let unitText = s.Substring(k, u - k)
                            match unitTicks unitText with
                            | None -> Error("unknown unit '" + unitText + "' (use d, h, m, s or ms)")
                            | Some(rank, mult) ->
                                if rank = lastRank then
                                    Error("unit '" + unitText + "' given twice")
                                elif rank < lastRank then
                                    Error "units must go from largest to smallest (e.g. 1h30m)"
                                else
                                    match scaled wholeText frac mult with
                                    | None -> Error "duration is too large"
                                    | Some t when t > Int64.MaxValue - total -> Error "duration is too large"
                                    | Some t -> go u (total + t) rank
        if s = "" then Error durationHelp else go 0 0L -1

    /// A duration made of `number unit` parts, from the largest unit to the smallest: `d`, `h`, `m`
    /// (minutes), `s` and `ms`, e.g. `5s`, `250ms`, `1h30m`, `2d`, `1.5h`. A number without a unit is
    /// rejected (see `durationOrSeconds`); so is a negative value.
    let duration (s: string) : Result<TimeSpan, string> = durationTicks s |> Result.map TimeSpan.FromTicks

    /// Like `duration`, but a plain number (`90`, `1.5`) is a number of seconds.
    let durationOrSeconds (s: string) : Result<TimeSpan, string> =
        let j = scanWhile isDigit s 0
        let k = if j > 0 && j < s.Length && s.[j] = '.' then scanWhile isDigit s (j + 1) else j
        if j > 0 && k = s.Length && k <> j + 1 then
            match scaled (s.Substring(0, j)) (if k > j then s.Substring(j + 1) else "") ticksPerSecond with
            | Some t -> Ok(TimeSpan.FromTicks t)
            | None -> Error "duration is too large"
        else
            duration s

    /// A clock time `[d.]hh:mm:ss[.fffffff]` (`01:30:00`, `2.00:00:00`): hours 0 to 23, minutes and seconds 0 to 59.
    let timeSpan (s: string) : Result<TimeSpan, string> =
        let bad = Error "not a valid time span (expected [d.]hh:mm:ss, e.g. 01:30:00)"
        let parts = s.Split ':'
        if parts.Length <> 3 then
            bad
        else
            let dayAndHour = parts.[0].Split '.'
            let secParts = parts.[2].Split '.'
            let fracOk = secParts.Length = 1 || (secParts.Length = 2 && allDigits secParts.[1] && secParts.[1].Length <= 7)
            let two (x: string) = x.Length = 2 && allDigits x
            let hourText = dayAndHour.[dayAndHour.Length - 1]
            if dayAndHour.Length > 2 || (dayAndHour.Length = 2 && not (allDigits dayAndHour.[0])) || secParts.Length > 2
               || not (two hourText && two parts.[1] && two secParts.[0] && fracOk) then
                bad
            else
                let n (x: string) = Operators.int64 (Operators.int x)
                let h, m, sec = n hourText, n parts.[1], n secParts.[0]
                if h > 23L || m > 59L || sec > 59L then
                    Error "hours must be 0-23, minutes and seconds 0-59"
                else
                    let days = if dayAndHour.Length = 2 then whole dayAndHour.[0] else Some 0L
                    let fracTicks =
                        if secParts.Length = 2 then
                            (scaled "0" secParts.[1] ticksPerSecond).Value
                        else
                            0L
                    match days with
                    | Some d when d <= 10675199L ->
                        Ok(TimeSpan.FromTicks(d * 864000000000L + h * 36000000000L + m * 600000000L + sec * ticksPerSecond + fracTicks))
                    | _ -> Error "time span is too large"

    // --- dates and times (ISO 8601) ---

    type private Offset =
        | NoOffset
        | Zulu
        | Minutes of int

    type private Stamp =
        { Y: int
          Mo: int
          D: int
          H: int
          Mi: int
          S: int
          Ticks: int64
          Off: Offset }

    let private num (s: string) (start: int) (len: int) : int option =
        if start + len <= s.Length && allDigits (s.Substring(start, len)) then Some(Operators.int (s.Substring(start, len))) else None

    let private dateParts (s: string) : Result<int * int * int, string> =
        let bad = Error "not a valid date (expected yyyy-MM-dd)"
        if s.Length < 10 || s.[4] <> '-' || s.[7] <> '-' then
            bad
        else
            match num s 0 4, num s 5 2, num s 8 2 with
            | Some y, Some mo, Some d ->
                if y < 1 || mo < 1 || mo > 12 || d < 1 || d > DateTime.DaysInMonth(y, mo) then
                    Error "not a valid date (that day does not exist)"
                else
                    Ok(y, mo, d)
            | _ -> bad

    let private stamp (s: string) : Result<Stamp, string> =
        let bad = Error "not a valid date and time (expected yyyy-MM-ddTHH:mm[:ss[.fff]][Z|+hh:mm])"
        dateParts (if s.Length >= 10 then s.Substring(0, 10) else s)
        |> Result.bind (fun (y, mo, d) ->
            if s.Length < 16 || s.[10] <> 'T' || s.[13] <> ':' then
                bad
            else
                match num s 11 2, num s 14 2 with
                | Some h, Some mi ->
                    let mutable i = 16
                    let mutable sec = Some 0
                    if i < s.Length && s.[i] = ':' then
                        sec <- num s (i + 1) 2
                        i <- i + 3
                    let mutable ticks = Some 0L
                    if sec.IsSome && i < s.Length && s.[i] = '.' then
                        let e = scanWhile isDigit s (i + 1)
                        if e = i + 1 || e - i - 1 > 7 then
                            ticks <- None
                        else
                            ticks <- scaled "0" (s.Substring(i + 1, e - i - 1)) ticksPerSecond
                        i <- e
                    let off =
                        if i > s.Length then
                            None
                        elif i = s.Length then
                            Some NoOffset
                        elif s.[i] = 'Z' && i + 1 = s.Length then
                            Some Zulu
                        elif (s.[i] = '+' || s.[i] = '-') && s.Length = i + 6 && s.[i + 3] = ':' then
                            match num s (i + 1) 2, num s (i + 4) 2 with
                            | Some oh, Some om when oh <= 14 && om <= 59 ->
                                let m = oh * 60 + om
                                Some(Minutes(if s.[i] = '-' then -m else m))
                            | _ -> None
                        else
                            None
                    match sec, ticks, off with
                    | Some sec, Some ticks, Some off ->
                        if h > 23 || mi > 59 || sec > 59 then
                            Error "not a valid time (hours 0-23, minutes and seconds 0-59)"
                        else
                            Ok { Y = y; Mo = mo; D = d; H = h; Mi = mi; S = sec; Ticks = ticks; Off = off }
                    | _ -> bad
                | _ -> bad)

    /// An ISO 8601 date, `yyyy-MM-dd` (`2026-12-04`), as a `DateTime` at midnight with an unspecified kind.
    /// Impossible days (`2026-02-30`) are rejected.
    let date (s: string) : Result<DateTime, string> =
        if s.Length <> 10 then
            Error "not a valid date (expected yyyy-MM-dd)"
        else
            dateParts s |> Result.map (fun (y, mo, d) -> DateTime(y, mo, d))

    /// An ISO 8601 date and time, `yyyy-MM-ddTHH:mm[:ss[.fffffff]]` (`2026-12-04T09:30`), as a `DateTime`.
    /// A trailing `Z` makes it UTC; otherwise the kind is unspecified. Another offset is rejected: use
    /// `dateTimeOffset`.
    let dateTime (s: string) : Result<DateTime, string> =
        stamp s
        |> Result.bind (fun t ->
            match t.Off with
            | Minutes _ -> Error "has an offset (use a value that takes one, or write it without)"
            | off ->
                let kind = if off = Zulu then DateTimeKind.Utc else DateTimeKind.Unspecified
                Ok(DateTime(t.Y, t.Mo, t.D, t.H, t.Mi, t.S, kind).AddTicks t.Ticks))

    /// An ISO 8601 date and time with an offset, `yyyy-MM-ddTHH:mm[:ss[.fffffff]]` followed by `Z` or
    /// `+hh:mm` / `-hh:mm`. The offset is required, so the value never silently means local time.
    let dateTimeOffset (s: string) : Result<DateTimeOffset, string> =
        stamp s
        |> Result.bind (fun t ->
            let local = DateTime(t.Y, t.Mo, t.D, t.H, t.Mi, t.S, DateTimeKind.Unspecified).AddTicks t.Ticks
            match t.Off with
            | NoOffset -> Error "missing offset (add Z or +hh:mm)"
            | Zulu -> Ok(DateTimeOffset(local, TimeSpan.Zero))
            | Minutes m -> Ok(DateTimeOffset(local, TimeSpan.FromMinutes(Operators.float m))))

    // --- byte sizes ---

    let private sizeUnits (single: SizeBase) (u: string) : decimal option =
        let pow (b: decimal) (n: int) =
            let mutable r = 1M
            for _ in 1..n do
                r <- r * b
            r
        let level (c: char) =
            match c with
            | 'k' -> 1
            | 'm' -> 2
            | 'g' -> 3
            | 't' -> 4
            | 'p' -> 5
            | _ -> 0
        let lower = u.ToLowerInvariant()
        match lower with
        | "" | "b" -> Some 1M
        | _ when lower.Length = 1 && level lower.[0] > 0 ->
            Some(pow (if single = Binary then 1024M else 1000M) (level lower.[0]))
        | _ when lower.Length = 3 && level lower.[0] > 0 && lower.EndsWith "ib" -> Some(pow 1024M (level lower.[0]))
        | _ when lower.Length = 2 && level lower.[0] > 0 && lower.[1] = 'b' -> Some(pow 1000M (level lower.[0]))
        | _ -> None

    /// A byte size, `number[unit]`, as a whole number of bytes. Units ignore case: none or `B` (bytes),
    /// `KB MB GB TB PB` (powers of 1000), `KiB MiB GiB TiB PiB` (powers of 1024) and the single letters
    /// `k m g t p`, which `single` makes binary or SI. The number can have a fraction (`1.5GiB`) as long as
    /// the result is a whole number of bytes.
    let sizeWith (single: SizeBase) (s: string) : Result<int64, string> =
        let j = scanWhile isDigit s 0
        let k = if j > 0 && j < s.Length && s.[j] = '.' then scanWhile isDigit s (j + 1) else j
        if j = 0 || k = j + 1 then
            Error "not a valid size (expected e.g. 512, 10MB, 1.5GiB or 512k)"
        else
            let suffix = s.Substring k
            match sizeUnits single suffix with
            | None when suffix = "" || scanWhile isLetter suffix 0 = suffix.Length ->
                Error("unknown size unit '" + suffix + "' (use B, KB, KiB, MB, MiB, GB, GiB, TB, TiB, PB or PiB)")
            | None -> Error "not a valid size (expected e.g. 512, 10MB, 1.5GiB or 512k)"
            | Some mult ->
                let frac = if k > j then s.Substring(j + 1, k - j - 1) else ""
                if j > 19 then
                    Error "size is too large"
                elif frac.Length > 9 then
                    Error "too many decimal places (at most 9)"
                else
                    let mutable w = 0M
                    for c in s.Substring(0, j) do
                        w <- w * 10M + Operators.decimal (digitValue c)
                    let mutable f = 0M
                    let mutable scale = 1M
                    for c in frac do
                        f <- f * 10M + Operators.decimal (digitValue c)
                        scale <- scale * 10M
                    let numerator = f * mult
                    if numerator % scale <> 0M then
                        Error "not a whole number of bytes"
                    else
                        let bytes = w * mult + numerator / scale
                        if bytes > 9223372036854775807M then Error "size is too large" else Ok(Operators.int64 bytes)

    /// A byte size with binary single-letter units (`512k` is 524288); see `sizeWith`.
    let size (s: string) : Result<int64, string> = sizeWith Binary s

    // --- files and standard input ---

    /// A file path, or `-` for standard input. Parsing never reads anything: it only says which of the two was
    /// given (`Input.Stdin` or `Input.Path`); open it at the edge with `Input.openRead` or `Input.readAllText`.
    /// An empty value is rejected.
    let fileOrStdin (s: string) : Result<Input, string> =
        if s = "" then Error "expected a file path, or - for standard input"
        elif s = "-" then Ok Input.Stdin
        else Ok(Input.Path s)

    /// A file path: any non-empty value, returned as typed. Nothing is checked on disk, so it is pure and works
    /// under Fable; see `existingFile` for the check.
    let file (s: string) : Result<string, string> =
        if s = "" then Error "expected a file path" else Ok s

    /// A directory path: any non-empty value, returned as typed. Nothing is checked on disk; see `existingDir`.
    let dir (s: string) : Result<string, string> =
        if s = "" then Error "expected a directory path" else Ok s

    /// A path of a file that exists according to `fs` (`FileSystem.system` on .NET).
    let existingFile (fs: FileSystem) : string -> Result<string, string> =
        file
        |> andThen (fun p ->
            if fs.FileExists p then Ok p
            elif fs.DirectoryExists p then Error "is a directory, not a file"
            else Error "file not found")

    /// A path of a directory that exists according to `fs` (`FileSystem.system` on .NET).
    let existingDir (fs: FileSystem) : string -> Result<string, string> =
        dir
        |> andThen (fun p ->
            if fs.DirectoryExists p then Ok p
            elif fs.FileExists p then Error "is a file, not a directory"
            else Error "directory not found")

    /// `fileOrStdin` where a path must be a file that exists according to `fs`; `-` needs no file.
    let existingFileOrStdin (fs: FileSystem) : string -> Result<Input, string> =
        fileOrStdin
        |> andThen (fun i ->
            match i with
            | Input.Stdin -> Ok i
            | Input.Path p -> existingFile fs p |> Result.map (fun _ -> i))

    // --- parsers with a default value name and hint ---

    /// The parsers above that have a sensible value name or completion hint, for `Arg.typedWith`.
    module Described =
        let duration : ValueParser<TimeSpan> = describe "DURATION" None duration
        let durationOrSeconds : ValueParser<TimeSpan> = describe "DURATION" None durationOrSeconds
        let timeSpan : ValueParser<TimeSpan> = describe "TIME" None timeSpan
        let size : ValueParser<int64> = describe "SIZE" None size
        let date : ValueParser<DateTime> = describe "DATE" None date
        let dateTime : ValueParser<DateTime> = describe "DATETIME" None dateTime
        let dateTimeOffset : ValueParser<DateTimeOffset> = describe "DATETIME" None dateTimeOffset
        let guid : ValueParser<Guid> = describe "GUID" None guid
        let uri : ValueParser<Uri> = describe "URI" None uri
        let ipv4 : ValueParser<byte[]> = describe "IPV4" None ipv4
        /// A file path (not checked) with the `<FILE>` name and a file completion hint.
        let file : ValueParser<string> = describe "FILE" (Some FilePath) file
        /// A directory path (not checked) with the `<DIR>` name and a directory completion hint.
        let dir : ValueParser<string> = describe "DIR" (Some DirPath) dir
        /// A path of an existing file according to `fs`.
        let existingFile (fs: FileSystem) : ValueParser<string> = describe "FILE" (Some FilePath) (existingFile fs)
        /// A path of an existing directory according to `fs`.
        let existingDir (fs: FileSystem) : ValueParser<string> = describe "DIR" (Some DirPath) (existingDir fs)
        /// `-` or a path of an existing file according to `fs`; marks the arg as reading stdin.
        let existingFileOrStdin (fs: FileSystem) : ValueParser<Input> =
            { describe "FILE" (Some FilePath) (existingFileOrStdin fs) with ReadsStdin = true }
        /// A file path or `-` for standard input; completes paths and marks the arg as reading stdin.
        let fileOrStdin : ValueParser<Input> =
            { describe "FILE" (Some FilePath) fileOrStdin with ReadsStdin = true }

/// Opening an `Input` at the edge of the program (.NET only: Fable has no standard input stream).
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Input =
    /// Whether the input is standard input.
    let isStdin (i: Input) : bool =
        match i with
        | Input.Stdin -> true
        | Input.Path _ -> false

#if !FABLE_COMPILER
    /// Open the input for reading, taking standard input from `stdin` (a fake in tests).
    let openReadWith (stdin: unit -> IO.Stream) (i: Input) : IO.Stream =
        match i with
        | Input.Stdin -> stdin ()
        | Input.Path p -> upcast IO.File.OpenRead p

    /// Open the input for reading: the file, or the process's standard input for `-`.
    let openRead (i: Input) : IO.Stream = openReadWith Console.OpenStandardInput i

    /// Read all of the input as UTF-8 text (a byte order mark is honoured), taking standard input from `stdin`.
    let readAllTextWith (stdin: unit -> IO.Stream) (i: Input) : string =
        use stream = openReadWith stdin i
        use reader = new IO.StreamReader(stream, Text.UTF8Encoding(false), true)
        reader.ReadToEnd()

    /// Read all of the input as UTF-8 text: the file, or the process's standard input for `-`.
    let readAllText (i: Input) : string = readAllTextWith Console.OpenStandardInput i
#endif
