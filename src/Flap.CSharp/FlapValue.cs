#pragma warning disable CS8619

namespace Flap.CSharp;

/// <summary>C# twins of the F# <c>Value</c> module: the same functions, named in PascalCase, as extension methods where the F# function takes the value last.</summary>
public static partial class FlapValue
{
    /// <summary>
    /// Convert the parsed value with a function that can fail, with the reason as the error.
    /// </summary>
    public static global::Flap.CSharp.Result<TB, string> AndThen<TA, TB>(global::System.Func<TA, global::Flap.CSharp.Result<TB, string>> f, global::System.Func<string, global::Flap.CSharp.Result<TA, string>> p, string s)
    {
        var result = global::Flap.Value.andThen<TA, TB>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<TA, global::Microsoft.FSharp.Core.FSharpResult<TB, string>>((v1) => global::Flap.CSharp.Fs.ResultFrom<TB, string, TB, string>(f(v1), v2 => v2, v3 => v3)), global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>>((v4) => global::Flap.CSharp.Fs.ResultFrom<TA, string, TA, string>(p(v4), v5 => v5, v6 => v6)), s);
        return global::Flap.CSharp.Fs.ResultTo<TB, string, TB, string>(result, v7 => v7, v8 => v8);
    }

    /// <summary>
    /// Accept only values of at least `lo`.
    /// </summary>
    public static global::System.Func<string, global::Flap.CSharp.Result<T, string>> AtLeast<T>(T lo, global::System.Func<string, global::Flap.CSharp.Result<T, string>> p)
    {
        var result = global::Flap.Value.atLeast<T>(lo, global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => global::Flap.CSharp.Fs.ResultFrom<T, string, T, string>(p(v1), v2 => v2, v3 => v3)));
        return ((v4) => global::Flap.CSharp.Fs.ResultTo<T, string, T, string>(result.Invoke(v4), v5 => v5, v6 => v6));
    }

    /// <summary>
    /// Accept only values of at most `hi`.
    /// </summary>
    public static global::System.Func<string, global::Flap.CSharp.Result<T, string>> AtMost<T>(T hi, global::System.Func<string, global::Flap.CSharp.Result<T, string>> p)
    {
        var result = global::Flap.Value.atMost<T>(hi, global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => global::Flap.CSharp.Fs.ResultFrom<T, string, T, string>(p(v1), v2 => v2, v3 => v3)));
        return ((v4) => global::Flap.CSharp.Fs.ResultTo<T, string, T, string>(result.Invoke(v4), v5 => v5, v6 => v6));
    }

    /// <summary>
    /// Same as `andThen`.
    /// </summary>
    public static global::System.Func<string, global::Flap.CSharp.Result<TB, string>> Bind<TA, TB>(global::System.Func<TA, global::Flap.CSharp.Result<TB, string>> f, global::System.Func<string, global::Flap.CSharp.Result<TA, string>> p)
    {
        var result = global::Flap.Value.bind<TA, TB>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<TA, global::Microsoft.FSharp.Core.FSharpResult<TB, string>>((v1) => global::Flap.CSharp.Fs.ResultFrom<TB, string, TB, string>(f(v1), v2 => v2, v3 => v3)), global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>>((v4) => global::Flap.CSharp.Fs.ResultFrom<TA, string, TA, string>(p(v4), v5 => v5, v6 => v6)));
        return ((v7) => global::Flap.CSharp.Fs.ResultTo<TB, string, TB, string>(result.Invoke(v7), v8 => v8, v9 => v9));
    }

    /// <summary>C# twin of <c>Value.bool</c>.</summary>
    public static global::Flap.CSharp.Result<bool, string> Bool(string s)
    {
        var result = global::Flap.Value.@bool(s);
        return global::Flap.CSharp.Fs.ResultTo<bool, string, bool, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// An ISO 8601 date, `yyyy-MM-dd` (`2026-12-04`), as a `DateTime` at midnight with an unspecified kind.
    /// Impossible days (`2026-02-30`) are rejected.
    /// </summary>
    public static global::Flap.CSharp.Result<global::System.DateTime, string> Date(string s)
    {
        var result = global::Flap.Value.date(s);
        return global::Flap.CSharp.Fs.ResultTo<global::System.DateTime, string, global::System.DateTime, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// An ISO 8601 date and time, `yyyy-MM-ddTHH:mm[:ss[.fffffff]]` (`2026-12-04T09:30`), as a `DateTime`.
    /// A trailing `Z` makes it UTC; otherwise the kind is unspecified. Another offset is rejected: use
    /// `dateTimeOffset`.
    /// </summary>
    public static global::Flap.CSharp.Result<global::System.DateTime, string> DateTime(string s)
    {
        var result = global::Flap.Value.dateTime(s);
        return global::Flap.CSharp.Fs.ResultTo<global::System.DateTime, string, global::System.DateTime, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// An ISO 8601 date and time with an offset, `yyyy-MM-ddTHH:mm[:ss[.fffffff]]` followed by `Z` or
    /// `+hh:mm` / `-hh:mm`. The offset is required, so the value never silently means local time.
    /// </summary>
    public static global::Flap.CSharp.Result<global::System.DateTimeOffset, string> DateTimeOffset(string s)
    {
        var result = global::Flap.Value.dateTimeOffset(s);
        return global::Flap.CSharp.Fs.ResultTo<global::System.DateTimeOffset, string, global::System.DateTimeOffset, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// A decimal number: optional sign, digits and a `.` fraction, whatever the culture (no exponent, no grouping).
    /// </summary>
    public static global::Flap.CSharp.Result<global::System.Decimal, string> Decimal(string s)
    {
        var result = global::Flap.Value.@decimal(s);
        return global::Flap.CSharp.Fs.ResultTo<global::System.Decimal, string, global::System.Decimal, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// Wrap a parser with a default value name and completion hint, for `Arg.typedWith` / `Arg.parserWith`.
    /// </summary>
    public static global::Flap.ValueParser<T> Describe<T>(string name, global::Flap.ValueHint? hint, global::System.Func<string, global::Flap.CSharp.Result<T, string>> p) =>
        global::Flap.Value.describe<T>(name, global::Flap.CSharp.Fs.OptionFromRef<global::Flap.ValueHint, global::Flap.ValueHint>(hint, v1 => v1), global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v2) => global::Flap.CSharp.Fs.ResultFrom<T, string, T, string>(p(v2), v3 => v3, v4 => v4)));

    /// <summary>
    /// A directory path: any non-empty value, returned as typed. Nothing is checked on disk; see `existingDir`.
    /// </summary>
    public static global::Flap.CSharp.Result<string, string> Dir(string s)
    {
        var result = global::Flap.Value.dir(s);
        return global::Flap.CSharp.Fs.ResultTo<string, string, string, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// A duration made of `number unit` parts, from the largest unit to the smallest: `d`, `h`, `m`
    /// (minutes), `s` and `ms`, e.g. `5s`, `250ms`, `1h30m`, `2d`, `1.5h`. A number without a unit is
    /// rejected (see `durationOrSeconds`); so is a negative value.
    /// </summary>
    public static global::Flap.CSharp.Result<global::System.TimeSpan, string> Duration(string s)
    {
        var result = global::Flap.Value.duration(s);
        return global::Flap.CSharp.Fs.ResultTo<global::System.TimeSpan, string, global::System.TimeSpan, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// Like `duration`, but a plain number (`90`, `1.5`) is a number of seconds.
    /// </summary>
    public static global::Flap.CSharp.Result<global::System.TimeSpan, string> DurationOrSeconds(string s)
    {
        var result = global::Flap.Value.durationOrSeconds(s);
        return global::Flap.CSharp.Fs.ResultTo<global::System.TimeSpan, string, global::System.TimeSpan, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// A path of a directory that exists according to `fs` (`FileSystem.system` on .NET).
    /// </summary>
    public static global::System.Func<string, global::Flap.CSharp.Result<string, string>> ExistingDir(global::Flap.FileSystem fs)
    {
        var result = global::Flap.Value.existingDir(fs);
        return ((v1) => global::Flap.CSharp.Fs.ResultTo<string, string, string, string>(result.Invoke(v1), v2 => v2, v3 => v3));
    }

    /// <summary>
    /// A path of a file that exists according to `fs` (`FileSystem.system` on .NET).
    /// </summary>
    public static global::System.Func<string, global::Flap.CSharp.Result<string, string>> ExistingFile(global::Flap.FileSystem fs)
    {
        var result = global::Flap.Value.existingFile(fs);
        return ((v1) => global::Flap.CSharp.Fs.ResultTo<string, string, string, string>(result.Invoke(v1), v2 => v2, v3 => v3));
    }

    /// <summary>
    /// `fileOrStdin` where a path must be a file that exists according to `fs`; `-` needs no file.
    /// </summary>
    public static global::System.Func<string, global::Flap.CSharp.Result<global::Flap.Input, string>> ExistingFileOrStdin(global::Flap.FileSystem fs)
    {
        var result = global::Flap.Value.existingFileOrStdin(fs);
        return ((v1) => global::Flap.CSharp.Fs.ResultTo<global::Flap.Input, string, global::Flap.Input, string>(result.Invoke(v1), v2 => v2, v3 => v3));
    }

    /// <summary>
    /// A file path: any non-empty value, returned as typed. Nothing is checked on disk, so it is pure and works
    /// under Fable; see `existingFile` for the check.
    /// </summary>
    public static global::Flap.CSharp.Result<string, string> File(string s)
    {
        var result = global::Flap.Value.file(s);
        return global::Flap.CSharp.Fs.ResultTo<string, string, string, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// A file path, or `-` for standard input. Parsing never reads anything: it only says which of the two was
    /// given (`Input.Stdin` or `Input.Path`); open it at the edge with `Input.openRead` or `Input.readAllText`.
    /// An empty value is rejected.
    /// </summary>
    public static global::Flap.CSharp.Result<global::Flap.Input, string> FileOrStdin(string s)
    {
        var result = global::Flap.Value.fileOrStdin(s);
        return global::Flap.CSharp.Fs.ResultTo<global::Flap.Input, string, global::Flap.Input, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// Accept only values for which `pred` holds; otherwise fail with `message`.
    /// </summary>
    public static global::Flap.CSharp.Result<TA, string> Filter<TA>(global::System.Func<TA, bool> pred, string message, global::System.Func<string, global::Flap.CSharp.Result<TA, string>> p, string s)
    {
        var result = global::Flap.Value.filter<TA>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<TA, bool>((v1) => pred(v1)), message, global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>>((v2) => global::Flap.CSharp.Fs.ResultFrom<TA, string, TA, string>(p(v2), v3 => v3, v4 => v4)), s);
        return global::Flap.CSharp.Fs.ResultTo<TA, string, TA, string>(result, v5 => v5, v6 => v6);
    }

    /// <summary>C# twin of <c>Value.float</c>.</summary>
    public static global::Flap.CSharp.Result<global::System.Double, string> Float(string s)
    {
        var result = global::Flap.Value.@float(s);
        return global::Flap.CSharp.Fs.ResultTo<global::System.Double, string, global::System.Double, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// The dotted-quad text of four bytes, the inverse of `ipv4`.
    /// </summary>
    public static string FormatIpv4(global::System.Byte[] bytes) =>
        global::Flap.Value.formatIpv4(bytes);

    /// <summary>
    /// A GUID in its canonical form, `8-4-4-4-12` hex digits.
    /// </summary>
    public static global::Flap.CSharp.Result<global::System.Guid, string> Guid(string s)
    {
        var result = global::Flap.Value.guid(s);
        return global::Flap.CSharp.Fs.ResultTo<global::System.Guid, string, global::System.Guid, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>C# twin of <c>Value.int</c>.</summary>
    public static global::Flap.CSharp.Result<int, string> Int(string s)
    {
        var result = global::Flap.Value.@int(s);
        return global::Flap.CSharp.Fs.ResultTo<int, string, int, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>C# twin of <c>Value.int64</c>.</summary>
    public static global::Flap.CSharp.Result<long, string> Int64(string s)
    {
        var result = global::Flap.Value.int64(s);
        return global::Flap.CSharp.Fs.ResultTo<long, string, long, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// An IPv4 address in dotted-quad form (`192.168.0.1`) as its four bytes. Strict: exactly four decimal parts of
    /// 0 to 255, no sign, no spaces, and no leading zeros (`010` is ambiguous: some tools read it as octal), so
    /// `127.1` and `0x7f.0.0.1` are rejected. Hand-written, so it is culture-invariant and works under Fable.
    /// </summary>
    public static global::Flap.CSharp.Result<global::System.Byte[], string> Ipv4(string s)
    {
        var result = global::Flap.Value.ipv4(s);
        return global::Flap.CSharp.Fs.ResultTo<global::System.Byte[], string, global::System.Byte[], string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// Convert the parsed value. `Value.int |&gt; Value.map (fun n -&gt; n * 1000)`.
    /// </summary>
    public static global::Flap.CSharp.Result<TB, string> Map<TA, TB>(global::System.Func<TA, TB> f, global::System.Func<string, global::Flap.CSharp.Result<TA, string>> p, string s)
    {
        var result = global::Flap.Value.map<TA, TB>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<TA, TB>((v1) => f(v1)), global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>>((v2) => global::Flap.CSharp.Fs.ResultFrom<TA, string, TA, string>(p(v2), v3 => v3, v4 => v4)), s);
        return global::Flap.CSharp.Fs.ResultTo<TB, string, TB, string>(result, v5 => v5, v6 => v6);
    }

    /// <summary>
    /// Change the reason of a failure (`Value.int |&gt; Value.mapError (fun _ -&gt; &quot;expected a whole number&quot;)`).
    /// </summary>
    public static global::Flap.CSharp.Result<TA, string> MapError<TA>(global::System.Func<string, string> f, global::System.Func<string, global::Flap.CSharp.Result<TA, string>> p, string s)
    {
        var result = global::Flap.Value.mapError<TA>(global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, string>((v1) => f(v1)), global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<TA, string>>((v2) => global::Flap.CSharp.Fs.ResultFrom<TA, string, TA, string>(p(v2), v3 => v3, v4 => v4)), s);
        return global::Flap.CSharp.Fs.ResultTo<TA, string, TA, string>(result, v5 => v5, v6 => v6);
    }

    /// <summary>
    /// Map a string to one of the given cases.
    /// </summary>
    public static global::Flap.CSharp.Result<T, string> OneOf<T>(global::System.Collections.Generic.IEnumerable<(string, T)> cases, string s)
    {
        var result = global::Flap.Value.oneOf<T>(global::Flap.CSharp.Fs.ListFrom<(string, T), global::System.Tuple<string, T>>(cases, v1 => global::System.Tuple.Create(v1.Item1, v1.Item2)), s);
        return global::Flap.CSharp.Fs.ResultTo<T, string, T, string>(result, v2 => v2, v3 => v3);
    }

    /// <summary>
    /// Accept only values from `lo` to `hi`, both included. Works with any parser of a comparable value:
    /// `Value.int |&gt; Value.range 1 65535`.
    /// </summary>
    public static global::System.Func<string, global::Flap.CSharp.Result<T, string>> Range<T>(T lo, T hi, global::System.Func<string, global::Flap.CSharp.Result<T, string>> p)
    {
        var result = global::Flap.Value.range<T>(lo, hi, global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<T, string>>((v1) => global::Flap.CSharp.Fs.ResultFrom<T, string, T, string>(p(v1), v2 => v2, v3 => v3)));
        return ((v4) => global::Flap.CSharp.Fs.ResultTo<T, string, T, string>(result.Invoke(v4), v5 => v5, v6 => v6));
    }

    /// <summary>
    /// A byte size with binary single-letter units (`512k` is 524288); see `sizeWith`.
    /// </summary>
    public static global::Flap.CSharp.Result<long, string> Size(string s)
    {
        var result = global::Flap.Value.size(s);
        return global::Flap.CSharp.Fs.ResultTo<long, string, long, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// A byte size, `number[unit]`, as a whole number of bytes. Units ignore case: none or `B` (bytes),
    /// `KB MB GB TB PB` (powers of 1000), `KiB MiB GiB TiB PiB` (powers of 1024) and the single letters
    /// `k m g t p`, which `single` makes binary or SI. The number can have a fraction (`1.5GiB`) as long as
    /// the result is a whole number of bytes.
    /// </summary>
    public static global::Flap.CSharp.Result<long, string> SizeWith(global::Flap.SizeBase single, string s)
    {
        var result = global::Flap.Value.sizeWith(single, s);
        return global::Flap.CSharp.Fs.ResultTo<long, string, long, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>C# twin of <c>Value.string</c>.</summary>
    public static global::Flap.CSharp.Result<string, string> String(string s)
    {
        var result = global::Flap.Value.@string(s);
        return global::Flap.CSharp.Fs.ResultTo<string, string, string, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// A clock time `[d.]hh:mm:ss[.fffffff]` (`01:30:00`, `2.00:00:00`): hours 0 to 23, minutes and seconds 0 to 59.
    /// </summary>
    public static global::Flap.CSharp.Result<global::System.TimeSpan, string> TimeSpan(string s)
    {
        var result = global::Flap.Value.timeSpan(s);
        return global::Flap.CSharp.Fs.ResultTo<global::System.TimeSpan, string, global::System.TimeSpan, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>C# twin of <c>Value.uint</c>.</summary>
    public static global::Flap.CSharp.Result<global::System.UInt32, string> Uint(string s)
    {
        var result = global::Flap.Value.@uint(s);
        return global::Flap.CSharp.Fs.ResultTo<global::System.UInt32, string, global::System.UInt32, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>C# twin of <c>Value.uint64</c>.</summary>
    public static global::Flap.CSharp.Result<global::System.UInt64, string> Uint64(string s)
    {
        var result = global::Flap.Value.uint64(s);
        return global::Flap.CSharp.Fs.ResultTo<global::System.UInt64, string, global::System.UInt64, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// An absolute URI with a scheme of two or more letters (`https://example.com/x`, `mailto:a@b.c`).
    /// A file path is not a URI.
    /// </summary>
    public static global::Flap.CSharp.Result<global::System.Uri, string> Uri(string s)
    {
        var result = global::Flap.Value.uri(s);
        return global::Flap.CSharp.Fs.ResultTo<global::System.Uri, string, global::System.Uri, string>(result, v1 => v1, v2 => v2);
    }

    /// <summary>
    /// An absolute URI whose scheme is one of `schemes` (compared ignoring case).
    /// </summary>
    public static global::System.Func<string, global::Flap.CSharp.Result<global::System.Uri, string>> UriWithSchemes(global::System.Collections.Generic.IEnumerable<string> schemes, global::System.Func<string, global::Flap.CSharp.Result<global::System.Uri, string>> p)
    {
        var result = global::Flap.Value.uriWithSchemes(global::Flap.CSharp.Fs.ListFrom<string, string>(schemes, v1 => v1), global::Microsoft.FSharp.Core.FuncConvert.FromFunc<string, global::Microsoft.FSharp.Core.FSharpResult<global::System.Uri, string>>((v2) => global::Flap.CSharp.Fs.ResultFrom<global::System.Uri, string, global::System.Uri, string>(p(v2), v3 => v3, v4 => v4)));
        return ((v5) => global::Flap.CSharp.Fs.ResultTo<global::System.Uri, string, global::System.Uri, string>(result.Invoke(v5), v6 => v6, v7 => v7));
    }

}
