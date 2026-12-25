using System.Numerics;
using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Test;

/// <summary>Compares each integer instruction with BigInteger, mainly where a result enters or leaves the range of long.</summary>
public sealed class IntegerRangeTest
{
    private static readonly BigInteger s_two63 = BigInteger.One << 63;

    private static readonly BigInteger[] s_values =
    [
        s_two63 - 1, s_two63, s_two63 + 1, -s_two63, -s_two63 - 1, -s_two63 + 1, s_two63 << 40, -(s_two63 << 40),
        0, 1, -1, 2, -2, 3, 1L << 31, -(1L << 31), 1L << 32, 3_037_000_499, 3_037_000_500, -3_037_000_500, 1L << 62
    ];

    private static readonly BigInteger[] s_shifts = [0, 1, 2, 31, 32, 62, 63, 64, 65, 127, 128, 200];

    private static readonly Dictionary<OpCodes, Func<BigInteger, BigInteger, BigInteger>> s_operations = new()
    {
        [OpCodes.Add] = (a, b) => a + b, [OpCodes.AddImm] = (a, b) => a + b,
        [OpCodes.Sub] = (a, b) => a - b, [OpCodes.SubImm] = (a, b) => a - b,
        [OpCodes.Mul] = (a, b) => a * b, [OpCodes.MulImm] = (a, b) => a * b,
        [OpCodes.Div] = (a, b) => a / b, [OpCodes.DivImm] = (a, b) => a / b,
        [OpCodes.Mod] = (a, b) => a % b, [OpCodes.ModImm] = (a, b) => a % b,
        [OpCodes.And] = (a, b) => a & b, [OpCodes.Or] = (a, b) => a | b, [OpCodes.Xor] = (a, b) => a ^ b,
        [OpCodes.Shl] = (a, b) => a << (int)b, [OpCodes.ShlMem] = (a, b) => a << (int)b,
        [OpCodes.Shr] = (a, b) => a >> (int)b, [OpCodes.ShrMem] = (a, b) => a >> (int)b,
        [OpCodes.Inc] = (a, _) => a + 1, [OpCodes.Dec] = (a, _) => a - 1, [OpCodes.Not] = (a, _) => ~a
    };

    public static TheoryData<OpCodes> Operations() => new(s_operations.Keys);

    // Runs the instruction on slot 0, with the second operand in slot 1 and in constant 1.
    private static Executor Run(OpCodes code, BigInteger left, BigInteger right)
    {
        ScriptInstructionArgument[] operands = code switch
        {
            OpCodes.Inc or OpCodes.Dec or OpCodes.Not => [Args.Mem(0)],
            OpCodes.AddImm or OpCodes.SubImm or OpCodes.MulImm or OpCodes.DivImm or OpCodes.ModImm or OpCodes.Shl
                or OpCodes.Shr => [Args.Mem(0), Args.Const(1)],
            _ => [Args.Mem(0), Args.Mem(1)]
        };
        var executor = TestExecutor.Create(Args.Build("range", [VMValue.FromInteger(left), VMValue.FromInteger(right)],
            new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]),
            new ScriptInstruction(OpCodes.Load, [Args.Mem(1), Args.Const(1)]),
            new ScriptInstruction(code, operands)));
        Assert.True(executor.ExecuteScript(), $"{code} {left} {right}: {executor.LastError}");
        return executor;
    }

    private static long MemoryFor(BigInteger value) => value == (BigInteger)(long)BigInteger.Clamp(value, long.MinValue, long.MaxValue)
        ? 0
        : 56 + value.GetByteCount();

    [Theory]
    [MemberData(nameof(Operations))]
    public void Result_IsTheSameAsWithBigInteger(OpCodes code)
    {
        var shifts = code is OpCodes.Shl or OpCodes.ShlMem or OpCodes.Shr or OpCodes.ShrMem;
        var divides = code is OpCodes.Div or OpCodes.DivImm or OpCodes.Mod or OpCodes.ModImm;

        foreach (var left in s_values)
        foreach (var right in shifts ? s_shifts : s_values)
        {
            if (divides && right.IsZero)
                continue;

            var expected = s_operations[code](left, right);
            var executor = Run(code, left, right);
            var actual = executor.GetValueInMemory(0);

            Assert.True(expected == actual.AsInteger(), $"{code} {left} {right}: {actual} instead of {expected}");
            // The result must also be stored like the same number that was never larger or smaller.
            Assert.Equal(VMValue.FromInteger(expected), actual);
            Assert.Equal(VMValue.FromInteger(expected).GetHashCode(), actual.GetHashCode());
            Assert.Equal(expected.ToString(), actual.ToString());
            Assert.Equal(1024 * 40 + MemoryFor(expected) + MemoryFor(right), executor.UsedMemory);
        }
    }

    [Fact]
    public void Compare_IsTheSameAsWithBigInteger()
    {
        foreach (var left in s_values)
        foreach (var right in s_values)
        {
            Assert.Equal(left < right, Jumps(OpCodes.Jls, left, right));
            Assert.Equal(left == right, Jumps(OpCodes.Jeq, left, right));
            Assert.Equal(left > right, Jumps(OpCodes.Jgr, left, right));
            Assert.Equal(left == right, VMValue.FromInteger(left) == VMValue.FromInteger(right));
        }
    }

    private static bool Jumps(OpCodes jump, BigInteger left, BigInteger right)
    {
        var executor = TestExecutor.Create(Args.Build("compare",
            [VMValue.FromInteger(left), VMValue.FromInteger(right), VMValue.FromInteger(0), VMValue.FromInteger(1)],
            new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]),
            new ScriptInstruction(OpCodes.Load, [Args.Mem(1), Args.Const(1)]),
            new ScriptInstruction(OpCodes.Cmp, [Args.Mem(0), Args.Mem(1)]),
            new ScriptInstruction(jump, [Args.Label(5)]),
            new ScriptInstruction(OpCodes.Exit, [Args.Const(2)]),
            new ScriptInstruction(OpCodes.Exit, [Args.Const(3)])));

        Assert.True(executor.ExecuteScript());
        return executor.GetExitCode() == 1;
    }

    [Theory]
    [InlineData(OpCodes.Div)]
    [InlineData(OpCodes.DivImm)]
    [InlineData(OpCodes.Mod)]
    [InlineData(OpCodes.ModImm)]
    public void DivisionByZero_IsRefusedForEverySize(OpCodes code)
    {
        foreach (var left in s_values)
        {
            var immediate = code is OpCodes.DivImm or OpCodes.ModImm;
            var executor = TestExecutor.Create(Args.Build("zero", [VMValue.FromInteger(left), VMValue.FromInteger(0)],
                new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]),
                new ScriptInstruction(OpCodes.Load, [Args.Mem(1), Args.Const(1)]),
                new ScriptInstruction(code, [Args.Mem(0), immediate ? Args.Const(1) : Args.Mem(1)])));

            Assert.False(executor.ExecuteScript());
            Assert.Equal(ErrorCodes.VM2015_DivisionByZero, executor.LastError!.Code);
        }
    }
}
