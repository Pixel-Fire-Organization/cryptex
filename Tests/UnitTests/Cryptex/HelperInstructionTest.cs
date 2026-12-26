using System.Numerics;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Test;

/// <summary>Conversions, <c>pow</c>, <c>neg</c>, <c>abs</c>, <c>min</c>, <c>max</c>, <c>swap</c>, <c>type</c> and <c>jerr</c>.</summary>
public sealed class HelperInstructionTest
{
    private const ErrorCodes WRONG_KIND = ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation;

    private static readonly BigInteger s_large = BigInteger.Pow(10, 40);

    private static ScriptInstruction I(OpCodes code, params ScriptInstructionArgument[] args) => new(code, args);
    private static VMValue Int(BigInteger number) => VMValue.FromInteger(number);
    private static VMValue Float(decimal number) => VMValue.FromFloat(number);

    // Loads the values into the slots from 0 and runs one instruction on all of them.
    private static Executor Run(OpCodes code, params VMValue[] values)
    {
        var load = values.Select((_, i) => I(OpCodes.Load, Args.Mem(i), Args.Const(i)));
        var operands = Enumerable.Range(0, values.Length).Select(Args.Mem).ToArray();
        var executor = TestExecutor.Create(Args.Build("helpers", values, [.. load, I(code, operands)]));
        executor.ExecuteScript();
        return executor;
    }

    private static VMValue Result(OpCodes code, params VMValue[] values)
    {
        var executor = Run(code, values);
        Assert.Null(executor.LastError);
        Assert.Null(executor.PendingError);
        for (var i = 1; i < values.Length; i++)
            Assert.Equal(values[i], executor.GetValueInMemory(i));
        return executor.GetValueInMemory(0);
    }

    private static void Fails(ErrorCodes error, OpCodes code, params VMValue[] values)
        => Assert.Equal(error, Run(code, values).LastError?.Code);

    [Fact]
    public void IToF_IsExact()
    {
        var largest = new BigInteger(decimal.MaxValue);
        foreach (var number in (BigInteger[])[0, 5, -5, long.MaxValue, long.MinValue, largest, -largest, largest - 1])
        {
            var result = Result(OpCodes.IToF, Int(number));
            Assert.True(result.IsFloat);
            Assert.Equal(number, new BigInteger(result.AsFloat()));
        }
    }

    [Fact]
    public void IToF_SetsTheFlagOutsideTheRange()
    {
        var largest = new BigInteger(decimal.MaxValue);
        foreach (var number in (BigInteger[])[largest + 1, -largest - 1, BigInteger.One << 1000])
        {
            var executor = Run(OpCodes.IToF, Int(number));
            Assert.Null(executor.LastError);
            Assert.Equal(ErrorCodes.VM2040_IntegerOutsideFloatRange, executor.PendingError);
            Assert.Equal(Int(number), executor.GetValueInMemory(0));
        }
    }

    [Fact]
    public void FToI_CutsTheFractionOff()
    {
        foreach (var (number, expected) in ((decimal, BigInteger)[])[(2.7m, 2), (-2.7m, -2), (0.9m, 0), (-0.9m, 0), (3.00m, 3),
                     (decimal.MaxValue, new BigInteger(decimal.MaxValue)), (decimal.MinValue, new BigInteger(decimal.MinValue))])
            Assert.Equal(Int(expected), Result(OpCodes.FToI, Float(number)));
    }

    [Fact]
    public void Pow_AgreesWithBigInteger()
    {
        foreach (var number in (BigInteger[])[0, 1, -1, 2, -2, 3, 10, -10, long.MaxValue, long.MinValue, s_large])
        foreach (var exponent in (int[])[0, 1, 2, 3, 62, 63, 64])
            Assert.Equal(Int(BigInteger.Pow(number, exponent)), Result(OpCodes.Pow, Int(number), Int(exponent)));
    }

    [Fact]
    public void Pow_HandlesHugeExponents()
    {
        foreach (var exponent in (BigInteger[])[int.MaxValue, long.MaxValue, s_large + 1])
        {
            Assert.Equal(Int(0), Result(OpCodes.Pow, Int(0), Int(exponent)));
            Assert.Equal(Int(1), Result(OpCodes.Pow, Int(1), Int(exponent)));
            Assert.Equal(Int(-1), Result(OpCodes.Pow, Int(-1), Int(exponent)));
            Assert.Equal(Int(1), Result(OpCodes.Pow, Int(-1), Int(exponent + 1)));
            foreach (var number in (BigInteger[])[2, -2, s_large])
                Fails(ErrorCodes.VM2017_IntegerTooLarge, OpCodes.Pow, Int(number), Int(exponent));
        }
    }

    [Fact]
    public void Pow_ChecksTheExactLimit()
    {
        // 8 KiB are 65,536 bits, of which one is the sign.
        Assert.Equal(Int(BigInteger.One << 65_534), Result(OpCodes.Pow, Int(2), Int(65_534)));
        Fails(ErrorCodes.VM2017_IntegerTooLarge, OpCodes.Pow, Int(2), Int(65_536));
        Fails(ErrorCodes.VM2017_IntegerTooLarge, OpCodes.Pow, Int(3), Int(50_000));
        Fails(ErrorCodes.VM2012_InstructionArgumentIsOutOfRange, OpCodes.Pow, Int(2), Int(-1));
        Fails(ErrorCodes.VM2012_InstructionArgumentIsOutOfRange, OpCodes.Pow, Int(1), Int(-1));
    }

    [Fact]
    public void NegAndAbs_WorkForBothKinds()
    {
        foreach (var number in (BigInteger[])[0, 5, -5, long.MaxValue, long.MinValue, -(BigInteger)long.MinValue, s_large, -s_large])
        {
            Assert.Equal(Int(-number), Result(OpCodes.Neg, Int(number)));
            Assert.Equal(Int(BigInteger.Abs(number)), Result(OpCodes.Abs, Int(number)));
        }

        foreach (var number in (decimal[])[0.0m, 1.50m, -1.50m, decimal.MaxValue, decimal.MinValue])
        {
            Assert.Equal(Float(-number), Result(OpCodes.Neg, Float(number)));
            Assert.Equal(Float(Math.Abs(number)), Result(OpCodes.Abs, Float(number)));
        }

        Assert.Equal("-1.50", Result(OpCodes.Neg, Float(1.50m)).ToString());
        Assert.Equal("0.0", Result(OpCodes.Neg, Float(0.0m)).ToString());
    }

    [Fact]
    public void MinAndMax_KeepOneOfBoth()
    {
        foreach (var (small, large) in ((VMValue, VMValue)[])[(Int(3), Int(5)), (Int(-5), Int(3)), (Int(5), Int(s_large)),
                     (Int(-s_large), Int(long.MinValue)), (Float(1.5m), Float(1.51m)), (Float(-2), Float(0))])
        {
            Assert.Equal(small, Result(OpCodes.Min, small, large));
            Assert.Equal(small, Result(OpCodes.Min, large, small));
            Assert.Equal(large, Result(OpCodes.Max, small, large));
            Assert.Equal(large, Result(OpCodes.Max, large, small));
        }

        // Equal numbers: $A stays, with its scale.
        Assert.Equal("1.0", Result(OpCodes.Min, Float(1.0m), Float(1.00m)).ToString());
        Assert.Equal("1.0", Result(OpCodes.Max, Float(1.0m), Float(1.00m)).ToString());
    }

    [Fact]
    public void Swap_ExchangesAnyKinds()
    {
        VMValue[] values = [Int(s_large), VMValue.FromString("text"), Float(1.5m)];
        foreach (var first in values)
        foreach (var second in values)
        {
            var executor = Run(OpCodes.Swap, first, second);
            Assert.Null(executor.LastError);
            Assert.Equal((second, first), (executor.GetValueInMemory(0), executor.GetValueInMemory(1)));
            Assert.Equal(Run(OpCodes.Type, second, first).GetValueInMemory(1), executor.GetValueInMemory(1));
        }

        Fails(WRONG_KIND, OpCodes.Swap, Int(1), VMValue.Undefined);
        Fails(WRONG_KIND, OpCodes.Swap, VMValue.Undefined, Int(1));
    }

    [Fact]
    public void Swap_KeepsArraysAndCharges()
    {
        var executor = TestExecutor.Create(Args.Build("helpers", [Int(2), VMValue.FromString("text")],
            I(OpCodes.ArrCreate, Args.Mem(0), Args.Const(0)), I(OpCodes.Load, Args.Mem(1), Args.Const(1)),
            I(OpCodes.Swap, Args.Mem(0), Args.Mem(1)), I(OpCodes.Swap, Args.Mem(1), Args.Mem(1)),
            I(OpCodes.ArrLen, Args.Mem(2), Args.Mem(1)), I(OpCodes.Free, Args.Mem(0)), I(OpCodes.ArrFree, Args.Mem(1))));

        Assert.True(executor.ExecuteScript());
        Assert.Equal(Int(2), executor.GetValueInMemory(2));
        Assert.Equal(1024 * 40, executor.UsedMemory);
    }

    [Fact]
    public void Type_GivesTheNumberOfTheKind()
    {
        foreach (var (value, number) in ((VMValue, int)[])[(VMValue.Undefined, 0), (Int(5), 1), (Int(s_large), 1),
                     (Float(5), 2), (VMValue.FromString("5"), 3)])
            Assert.Equal(Int(number), Result(OpCodes.Type, Int(9), value));

        var executor = TestExecutor.Create(Args.Build("helpers", [Int(1)],
            I(OpCodes.ArrCreate, Args.Mem(0), Args.Const(0)), I(OpCodes.Type, Args.Mem(0), Args.Mem(0))));
        Assert.True(executor.ExecuteScript());
        Assert.Equal(Int(4), executor.GetValueInMemory(0));
    }

    [Fact]
    public void WrongKinds_StopTheScript()
    {
        var text = VMValue.FromString("1");
        foreach (var code in (OpCodes[])[OpCodes.IToF, OpCodes.FToI, OpCodes.Neg, OpCodes.Abs])
        {
            Fails(WRONG_KIND, code, text);
            Fails(WRONG_KIND, code, VMValue.Undefined);
        }

        Fails(WRONG_KIND, OpCodes.IToF, Float(1));
        Fails(WRONG_KIND, OpCodes.FToI, Int(1));
        foreach (var code in (OpCodes[])[OpCodes.Pow, OpCodes.Min, OpCodes.Max])
        foreach (var (left, right) in ((VMValue, VMValue)[])[(Int(1), Float(1)), (Float(1), Int(1)), (text, text), (Int(1), text),
                     (VMValue.Undefined, VMValue.Undefined), (Int(1), VMValue.Undefined)])
            Fails(WRONG_KIND, code, left, right);
        Fails(WRONG_KIND, OpCodes.Pow, Float(1), Float(1));
    }

    [Fact]
    public void JErr_JumpsAndKeepsTheFlag()
    {
        // 2: no error yet, so it does not jump. 4: jumps over the exit.
        var executor = TestExecutor.Create(Args.Build("helpers", [VMValue.FromString("x"), Int(1)],
            I(OpCodes.Load, Args.Mem(0), Args.Const(0)),
            I(OpCodes.StrLen, Args.Mem(1), Args.Mem(0)),
            I(OpCodes.JErr, Args.Label(5)),
            I(OpCodes.StrNum, Args.Mem(1), Args.Mem(0)),
            I(OpCodes.JErr, Args.Label(6)),
            I(OpCodes.Exit, Args.Const(1)),
            I(OpCodes.GetError, Args.Mem(2)),
            I(OpCodes.JErr, Args.Label(5))));

        Assert.True(executor.ExecuteScript());
        Assert.Equal(0, executor.GetExitCode());
        Assert.Equal([Int(1), Int(2032)], Enumerable.Range(1, 2).Select(executor.GetValueInMemory));
    }

    [Fact]
    public void Validator_ChecksTheTargetOfJErr()
    {
        var script = Args.Build("helpers", [], I(OpCodes.JErr, Args.Label(2)));

        Assert.Equal(ScriptValidationErrorCode.InvalidJumpTarget, Assert.Single(ScriptValidator.Validate(script).Errors).Code);
    }
}
