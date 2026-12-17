#pragma warning disable CS8619

namespace Flap.CSharp;

/// <summary>C# twins of the F# <c>Value</c> module: the same functions, named in PascalCase, as extension methods where the F# function takes the value last.</summary>
public static class FlapValue
{
    /// <summary>
    /// Convert the parsed value with a function that can fail, with the reason as the error.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<TB, string> AndThen<TA, TB>(global::System.Func<TA, global::Microsoft.FSharp.Core.FSharpResult<TB, string>> f, global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>> p, string s) =>
        global::Flap.Value.andThen<TA, TB>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<TA, global::Microsoft.FSharp.Core.FSharpResult<TB, string>>((v1) => f(v1)), global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>>((v2) => p(v2)), s);

    /// <summary>
    /// Accept only values of at least `lo`.
    /// </summary>
    public static global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>> AtLeast<T>(T lo, global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>> p)
    {
        var result = global::Flap.Value.atLeast<T>(lo, global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => p(v1)));
        return ((v2) => result.Invoke(v2));
    }

    /// <summary>
    /// Accept only values of at most `hi`.
    /// </summary>
    public static global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>> AtMost<T>(T hi, global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>> p)
    {
        var result = global::Flap.Value.atMost<T>(hi, global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => p(v1)));
        return ((v2) => result.Invoke(v2));
    }

    /// <summary>
    /// Same as `andThen`.
    /// </summary>
    public static global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<TB, string>> Bind<TA, TB>(global::System.Func<TA, global::Microsoft.FSharp.Core.FSharpResult<TB, string>> f, global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>> p)
    {
        var result = global::Flap.Value.bind<TA, TB>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<TA, global::Microsoft.FSharp.Core.FSharpResult<TB, string>>((v1) => f(v1)), global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>>((v2) => p(v2)));
        return ((v3) => result.Invoke(v3));
    }

    /// <summary>C# twin of <c>Value.bool</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<bool, string> Bool(string s) =>
        global::Flap.Value.@bool(s);

    /// <summary>
    /// An ISO 8601 date, `yyyy-MM-dd` (`2026-12-04`), as a `DateTime` at midnight with an unspecified kind.
    /// Impossible days (`2026-02-30`) are rejected.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.DateTime, string> Date(string s) =>
        global::Flap.Value.date(s);

    /// <summary>
    /// An ISO 8601 date and time, `yyyy-MM-ddTHH:mm[:ss[.fffffff]]` (`2026-12-04T09:30`), as a `DateTime`.
    /// A trailing `Z` makes it UTC; otherwise the kind is unspecified. Another offset is rejected: use
    /// `dateTimeOffset`.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.DateTime, string> DateTime(string s) =>
        global::Flap.Value.dateTime(s);

    /// <summary>
    /// An ISO 8601 date and time with an offset, `yyyy-MM-ddTHH:mm[:ss[.fffffff]]` followed by `Z` or
    /// `+hh:mm` / `-hh:mm`. The offset is required, so the value never silently means local time.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.DateTimeOffset, string> DateTimeOffset(string s) =>
        global::Flap.Value.dateTimeOffset(s);

    /// <summary>
    /// A decimal number: optional sign, digits and a `.` fraction, whatever the culture (no exponent, no grouping).
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.Decimal, string> Decimal(string s) =>
        global::Flap.Value.@decimal(s);

    /// <summary>
    /// Wrap a parser with a default value name and completion hint, for `Arg.typedWith` / `Arg.parserWith`.
    /// </summary>
    public static global::Flap.ValueParser<T> Describe<T>(string name, global::Flap.ValueHint? hint, global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>> p) =>
        global::Flap.Value.describe<T>(name, global::Microsoft.FSharp.Core.OptionModule.OfObj(hint), global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => p(v1)));

    /// <summary>
    /// A directory path: any non-empty value, returned as typed. Nothing is checked on disk; see `existingDir`.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<string, string> Dir(string s) =>
        global::Flap.Value.dir(s);

    /// <summary>
    /// A duration made of `number unit` parts, from the largest unit to the smallest: `d`, `h`, `m`
    /// (minutes), `s` and `ms`, e.g. `5s`, `250ms`, `1h30m`, `2d`, `1.5h`. A number without a unit is
    /// rejected (see `durationOrSeconds`); so is a negative value.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.TimeSpan, string> Duration(string s) =>
        global::Flap.Value.duration(s);

    /// <summary>
    /// Like `duration`, but a plain number (`90`, `1.5`) is a number of seconds.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.TimeSpan, string> DurationOrSeconds(string s) =>
        global::Flap.Value.durationOrSeconds(s);

    /// <summary>
    /// A path of a directory that exists according to `fs` (`FileSystem.system` on .NET).
    /// </summary>
    public static global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<string, string>> ExistingDir(global::Flap.FileSystem fs)
    {
        var result = global::Flap.Value.existingDir(fs);
        return ((v1) => result.Invoke(v1));
    }

    /// <summary>
    /// A path of a file that exists according to `fs` (`FileSystem.system` on .NET).
    /// </summary>
    public static global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<string, string>> ExistingFile(global::Flap.FileSystem fs)
    {
        var result = global::Flap.Value.existingFile(fs);
        return ((v1) => result.Invoke(v1));
    }

    /// <summary>
    /// `fileOrStdin` where a path must be a file that exists according to `fs`; `-` needs no file.
    /// </summary>
    public static global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<global::Flap.Input, string>> ExistingFileOrStdin(global::Flap.FileSystem fs)
    {
        var result = global::Flap.Value.existingFileOrStdin(fs);
        return ((v1) => result.Invoke(v1));
    }

    /// <summary>
    /// A file path: any non-empty value, returned as typed. Nothing is checked on disk, so it is pure and works
    /// under Fable; see `existingFile` for the check.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<string, string> File(string s) =>
        global::Flap.Value.file(s);

    /// <summary>
    /// A file path, or `-` for standard input. Parsing never reads anything: it only says which of the two was
    /// given (`Input.Stdin` or `Input.Path`); open it at the edge with `Input.openRead` or `Input.readAllText`.
    /// An empty value is rejected.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::Flap.Input, string> FileOrStdin(string s) =>
        global::Flap.Value.fileOrStdin(s);

    /// <summary>
    /// Accept only values for which `pred` holds; otherwise fail with `message`.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<TA, string> Filter<TA>(global::System.Func<TA, bool> pred, string message, global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>> p, string s) =>
        global::Flap.Value.filter<TA>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<TA, bool>((v1) => pred(v1)), message, global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>>((v2) => p(v2)), s);

    /// <summary>C# twin of <c>Value.float</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.Double, string> Float(string s) =>
        global::Flap.Value.@float(s);

    /// <summary>
    /// The dotted-quad text of four bytes, the inverse of `ipv4`.
    /// </summary>
    public static string FormatIpv4(global::System.Byte[] bytes) =>
        global::Flap.Value.formatIpv4(bytes);

    /// <summary>
    /// A GUID in its canonical form, `8-4-4-4-12` hex digits.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.Guid, string> Guid(string s) =>
        global::Flap.Value.guid(s);

    /// <summary>C# twin of <c>Value.int</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<int, string> Int(string s) =>
        global::Flap.Value.@int(s);

    /// <summary>C# twin of <c>Value.int64</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<long, string> Int64(string s) =>
        global::Flap.Value.int64(s);

    /// <summary>
    /// An IPv4 address in dotted-quad form (`192.168.0.1`) as its four bytes. Strict: exactly four decimal parts of
    /// 0 to 255, no sign, no spaces, and no leading zeros (`010` is ambiguous: some tools read it as octal), so
    /// `127.1` and `0x7f.0.0.1` are rejected. Hand-written, so it is culture-invariant and works under Fable.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.Byte[], string> Ipv4(string s) =>
        global::Flap.Value.ipv4(s);

    /// <summary>
    /// Convert the parsed value. `Value.int |&gt; Value.map (fun n -&gt; n * 1000)`.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<TB, string> Map<TA, TB>(global::System.Func<TA, TB> f, global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>> p, string s) =>
        global::Flap.Value.map<TA, TB>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<TA, TB>((v1) => f(v1)), global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>>((v2) => p(v2)), s);

    /// <summary>
    /// Change the reason of a failure (`Value.int |&gt; Value.mapError (fun _ -&gt; &quot;expected a whole number&quot;)`).
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<TA, string> MapError<TA>(global::System.Func<string, string> f, global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>> p, string s) =>
        global::Flap.Value.mapError<TA>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, string>((v1) => f(v1)), global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>>((v2) => p(v2)), s);

    /// <summary>
    /// Map a string to one of the given cases.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<T, string> OneOf<T>(global::System.Collections.Generic.IEnumerable<(string, T)> cases, string s) =>
        global::Flap.Value.oneOf<T>(global::Microsoft.FSharp.Collections.ListModule.OfSeq(global::System.Linq.Enumerable.Select(cases, v1 => global::System.Tuple.Create(v1.Item1, v1.Item2))), s);

    /// <summary>
    /// Accept only values from `lo` to `hi`, both included. Works with any parser of a comparable value:
    /// `Value.int |&gt; Value.range 1 65535`.
    /// </summary>
    public static global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>> Range<T>(T lo, T hi, global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>> p)
    {
        var result = global::Flap.Value.range<T>(lo, hi, global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => p(v1)));
        return ((v2) => result.Invoke(v2));
    }

    /// <summary>
    /// A byte size with binary single-letter units (`512k` is 524288); see `sizeWith`.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<long, string> Size(string s) =>
        global::Flap.Value.size(s);

    /// <summary>
    /// A byte size, `number[unit]`, as a whole number of bytes. Units ignore case: none or `B` (bytes),
    /// `KB MB GB TB PB` (powers of 1000), `KiB MiB GiB TiB PiB` (powers of 1024) and the single letters
    /// `k m g t p`, which `single` makes binary or SI. The number can have a fraction (`1.5GiB`) as long as
    /// the result is a whole number of bytes.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<long, string> SizeWith(global::Flap.SizeBase single, string s) =>
        global::Flap.Value.sizeWith(single, s);

    /// <summary>C# twin of <c>Value.string</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<string, string> String(string s) =>
        global::Flap.Value.@string(s);

    /// <summary>
    /// A clock time `[d.]hh:mm:ss[.fffffff]` (`01:30:00`, `2.00:00:00`): hours 0 to 23, minutes and seconds 0 to 59.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.TimeSpan, string> TimeSpan(string s) =>
        global::Flap.Value.timeSpan(s);

    /// <summary>C# twin of <c>Value.uint</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.UInt32, string> Uint(string s) =>
        global::Flap.Value.@uint(s);

    /// <summary>C# twin of <c>Value.uint64</c>.</summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.UInt64, string> Uint64(string s) =>
        global::Flap.Value.uint64(s);

    /// <summary>
    /// An absolute URI with a scheme of two or more letters (`https://example.com/x`, `mailto:a@b.c`).
    /// A file path is not a URI.
    /// </summary>
    public static global::Microsoft.FSharp.Core.FSharpResult<global::System.Uri, string> Uri(string s) =>
        global::Flap.Value.uri(s);

    /// <summary>
    /// An absolute URI whose scheme is one of `schemes` (compared ignoring case).
    /// </summary>
    public static global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<global::System.Uri, string>> UriWithSchemes(global::System.Collections.Generic.IEnumerable<string> schemes, global::System.Func<string, global::Microsoft.FSharp.Core.FSharpResult<global::System.Uri, string>> p)
    {
        var result = global::Flap.Value.uriWithSchemes(global::Microsoft.FSharp.Collections.ListModule.OfSeq(schemes), global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<global::System.Uri, string>>((v1) => p(v1)));
        return ((v2) => result.Invoke(v2));
    }

}
