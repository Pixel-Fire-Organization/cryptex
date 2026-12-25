using Cryptex.VM.Execution;

namespace Cryptex.VM.Hooks;

/// <summary>
///     A hook with no parameters. The C# types make the signature: <c>int</c>, <c>long</c> and <c>BigInteger</c> are
///     integers, <c>decimal</c> is a float, <c>string</c> is a string, <c>VMValue[]</c> is an array. Use <see cref="NoResult" /> if there is no result.
/// </summary>
/// <param name="name">A group and a name: <c>Player::Heal</c>.</param>
public abstract class Hook<TResult>(string name)
    : Hook(new HookSignature(name, [], HookType<TResult>.ResultKind))
{
    /// <inheritdoc cref="Hook.Execute" />
    protected abstract TResult Execute(CancellationToken cancellationToken);

    /// <inheritdoc />
    protected internal sealed override VMValue Execute(ReadOnlySpan<VMValue> arguments, CancellationToken cancellationToken)
        => HookType<TResult>.ToValue(Execute(cancellationToken));
}

/// <summary>
///     A hook with one parameter. The C# types make the signature: <c>int</c>, <c>long</c> and <c>BigInteger</c> are
///     integers, <c>decimal</c> is a float, <c>string</c> is a string, <c>VMValue[]</c> is an array. Use <see cref="NoResult" /> if there is no result.
/// </summary>
/// <param name="name">A group and a name: <c>Player::Heal</c>.</param>
public abstract class Hook<T1, TResult>(string name)
    : Hook(new HookSignature(name, [HookType<T1>.ParameterKind], HookType<TResult>.ResultKind))
{
    /// <inheritdoc cref="Hook.Execute" />
    protected abstract TResult Execute(T1 argument1, CancellationToken cancellationToken);

    /// <inheritdoc />
    protected internal sealed override VMValue Execute(ReadOnlySpan<VMValue> arguments, CancellationToken cancellationToken)
        => HookType<TResult>.ToValue(Execute(HookType<T1>.FromValue(arguments[0]), cancellationToken));

    internal sealed override void CheckRanges(ReadOnlySpan<VMValue> arguments)
    {
        HookType<T1>.CheckRange(arguments[0]);
    }
}

/// <summary>
///     A hook with 2 parameters. The C# types make the signature: <c>int</c>, <c>long</c> and <c>BigInteger</c> are
///     integers, <c>decimal</c> is a float, <c>string</c> is a string, <c>VMValue[]</c> is an array. Use <see cref="NoResult" /> if there is no result.
/// </summary>
/// <param name="name">A group and a name: <c>Player::Heal</c>.</param>
public abstract class Hook<T1, T2, TResult>(string name)
    : Hook(new HookSignature(name, [HookType<T1>.ParameterKind, HookType<T2>.ParameterKind], HookType<TResult>.ResultKind))
{
    /// <inheritdoc cref="Hook.Execute" />
    protected abstract TResult Execute(T1 argument1, T2 argument2, CancellationToken cancellationToken);

    /// <inheritdoc />
    protected internal sealed override VMValue Execute(ReadOnlySpan<VMValue> arguments, CancellationToken cancellationToken)
        => HookType<TResult>.ToValue(Execute(HookType<T1>.FromValue(arguments[0]), HookType<T2>.FromValue(arguments[1]), cancellationToken));

    internal sealed override void CheckRanges(ReadOnlySpan<VMValue> arguments)
    {
        HookType<T1>.CheckRange(arguments[0]);
        HookType<T2>.CheckRange(arguments[1]);
    }
}

/// <summary>
///     A hook with 3 parameters. The C# types make the signature: <c>int</c>, <c>long</c> and <c>BigInteger</c> are
///     integers, <c>decimal</c> is a float, <c>string</c> is a string, <c>VMValue[]</c> is an array. Use <see cref="NoResult" /> if there is no result.
/// </summary>
/// <param name="name">A group and a name: <c>Player::Heal</c>.</param>
public abstract class Hook<T1, T2, T3, TResult>(string name)
    : Hook(new HookSignature(name, [HookType<T1>.ParameterKind, HookType<T2>.ParameterKind, HookType<T3>.ParameterKind], HookType<TResult>.ResultKind))
{
    /// <inheritdoc cref="Hook.Execute" />
    protected abstract TResult Execute(T1 argument1, T2 argument2, T3 argument3, CancellationToken cancellationToken);

    /// <inheritdoc />
    protected internal sealed override VMValue Execute(ReadOnlySpan<VMValue> arguments, CancellationToken cancellationToken)
        => HookType<TResult>.ToValue(Execute(HookType<T1>.FromValue(arguments[0]), HookType<T2>.FromValue(arguments[1]), HookType<T3>.FromValue(arguments[2]), cancellationToken));

    internal sealed override void CheckRanges(ReadOnlySpan<VMValue> arguments)
    {
        HookType<T1>.CheckRange(arguments[0]);
        HookType<T2>.CheckRange(arguments[1]);
        HookType<T3>.CheckRange(arguments[2]);
    }
}

/// <summary>
///     A hook with 4 parameters. The C# types make the signature: <c>int</c>, <c>long</c> and <c>BigInteger</c> are
///     integers, <c>decimal</c> is a float, <c>string</c> is a string, <c>VMValue[]</c> is an array. Use <see cref="NoResult" /> if there is no result.
/// </summary>
/// <param name="name">A group and a name: <c>Player::Heal</c>.</param>
public abstract class Hook<T1, T2, T3, T4, TResult>(string name)
    : Hook(new HookSignature(name, [HookType<T1>.ParameterKind, HookType<T2>.ParameterKind, HookType<T3>.ParameterKind, HookType<T4>.ParameterKind], HookType<TResult>.ResultKind))
{
    /// <inheritdoc cref="Hook.Execute" />
    protected abstract TResult Execute(T1 argument1, T2 argument2, T3 argument3, T4 argument4, CancellationToken cancellationToken);

    /// <inheritdoc />
    protected internal sealed override VMValue Execute(ReadOnlySpan<VMValue> arguments, CancellationToken cancellationToken)
        => HookType<TResult>.ToValue(Execute(HookType<T1>.FromValue(arguments[0]), HookType<T2>.FromValue(arguments[1]), HookType<T3>.FromValue(arguments[2]), HookType<T4>.FromValue(arguments[3]), cancellationToken));

    internal sealed override void CheckRanges(ReadOnlySpan<VMValue> arguments)
    {
        HookType<T1>.CheckRange(arguments[0]);
        HookType<T2>.CheckRange(arguments[1]);
        HookType<T3>.CheckRange(arguments[2]);
        HookType<T4>.CheckRange(arguments[3]);
    }
}
