using System;
using System.Diagnostics.CodeAnalysis;

namespace Flap.CSharp;

/// <summary>
/// The outcome of something that can fail: a value, or an error. Flap's functions that return an F#
/// <c>Result</c> return this in C#, so no F# type shows up in your code.
/// </summary>
/// <typeparam name="T">The value of a success.</typeparam>
/// <typeparam name="TError">The error of a failure.</typeparam>
public sealed class Result<T, TError>
{
    private readonly T? _value;
    private readonly TError? _error;

    private Result(bool isOk, T? value, TError? error)
    {
        IsOk = isOk;
        _value = value;
        _error = error;
    }

    /// <summary>A success carrying <paramref name="value"/>.</summary>
    public static Result<T, TError> Ok(T value) => new(true, value, default);

    /// <summary>A failure carrying <paramref name="error"/>.</summary>
    public static Result<T, TError> Fail(TError error) => new(false, default, error);

    /// <summary>Whether this is a success.</summary>
    public bool IsOk { get; }

    /// <summary>Whether this is a failure.</summary>
    public bool IsError => !IsOk;

    /// <summary>The value of a success. Throws <see cref="InvalidOperationException"/> on a failure.</summary>
    public T Value => IsOk ? _value! : throw new InvalidOperationException("The result is an error: " + _error);

    /// <summary>The error of a failure. Throws <see cref="InvalidOperationException"/> on a success.</summary>
    public TError Error => IsOk ? throw new InvalidOperationException("The result is not an error.") : _error!;

    /// <summary>Get the value of a success; <c>false</c> (and the error) for a failure.</summary>
    public bool TryGetValue([MaybeNullWhen(false)] out T value, [MaybeNullWhen(true)] out TError error)
    {
        value = _value;
        error = _error;
        return IsOk;
    }

    /// <summary>Turn either side into one value.</summary>
    public TResult Match<TResult>(Func<T, TResult> ok, Func<TError, TResult> error) => IsOk ? ok(_value!) : error(_error!);

    /// <summary>Change the value of a success; a failure stays as it is.</summary>
    public Result<TNext, TError> Map<TNext>(Func<T, TNext> f) =>
        IsOk ? Result<TNext, TError>.Ok(f(_value!)) : Result<TNext, TError>.Fail(_error!);

    /// <summary>The value of a success, or <paramref name="fallback"/>.</summary>
    public T GetValueOrDefault(T fallback) => IsOk ? _value! : fallback;

    /// <inheritdoc />
    public override string ToString() => IsOk ? "Ok(" + _value + ")" : "Error(" + _error + ")";
}
