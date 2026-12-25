using System.Numerics;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Test;

public sealed class StringTest
{
    private const long PAGE = 1024 * 40;
    private const string EMOJI = "a\ud83d\ude00b"; // Two UTF-16 units between a and b.
    private const ErrorCodes WRONG_KIND = ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation;

    private static ScriptInstruction I(OpCodes code, params ScriptInstructionArgument[] args) => new(code, args);

    private static VMValue Text(string text) => VMValue.FromString(text);
    private static VMValue Number(BigInteger number) => VMValue.FromInteger(number);

    // Loads the values into the slots from 1, runs one instruction on them, and leaves its result in slot 0.
    private static Executor Run(OpCodes code, VMValue[] values, ExecutorLimits? limits = null)
    {
        var load = values.Select((_, i) => I(OpCodes.Load, Args.Mem(i + 1), Args.Const(i)));
        var operands = Enumerable.Range(0, values.Length + 1).Select(Args.Mem).ToArray();
        var executor = TestExecutor.Create(Args.Build("strings", values, [.. load, I(code, operands)]), limits);
        executor.ExecuteScript();
        return executor;
    }

    private static VMValue Result(OpCodes code, params VMValue[] values)
    {
        var executor = Run(code, values);
        Assert.Null(executor.LastError);
        Assert.Null(executor.PendingError);
        return executor.GetValueInMemory(0);
    }

    private static void SetsFlag(ErrorCodes error, OpCodes code, params VMValue[] values)
    {
        var executor = Run(code, values);
        Assert.Null(executor.LastError);
        Assert.Equal(error, executor.PendingError);
        Assert.True(executor.GetValueInMemory(0).IsUndefined);
    }

    private static void Fails(ErrorCodes error, OpCodes code, params VMValue[] values)
        => Assert.Equal(error, Run(code, values).LastError?.Code);

    [Theory]
    [InlineData("", 0)]
    [InlineData("abc", 3)]
    [InlineData("\u00e9", 1)]
    [InlineData(EMOJI, 4)]
    public void StrLen_CountsUnits(string text, int length) => Assert.Equal(Number(length), Result(OpCodes.StrLen, Text(text)));

    [Fact]
    public void StrChar_GivesTheCode()
    {
        Assert.Equal(Number('b'), Result(OpCodes.StrChar, Text("abc"), Number(1)));
        Assert.Equal(Number(0xd83d), Result(OpCodes.StrChar, Text(EMOJI), Number(1)));
        Assert.Equal(Number(0xde00), Result(OpCodes.StrChar, Text(EMOJI), Number(2)));
        foreach (var position in (BigInteger[])[-1, 3, BigInteger.One << 32, BigInteger.One << 70])
            SetsFlag(ErrorCodes.VM2031_StringPositionOutOfRange, OpCodes.StrChar, Text("abc"), Number(position));
        SetsFlag(ErrorCodes.VM2031_StringPositionOutOfRange, OpCodes.StrChar, Text(""), Number(0));
    }

    [Theory]
    [InlineData(1, 3, "bc")]
    [InlineData(0, 6, "abcdef")]
    [InlineData(2, 2, "")]
    [InlineData(6, 6, "")]
    [InlineData(5, 6, "f")]
    [InlineData(3, 2, null)]
    [InlineData(-1, 2, null)]
    [InlineData(0, 7, null)]
    [InlineData(7, 7, null)]
    [InlineData(0, -1, null)]
    public void StrSub_LeavesTheEndOut(int start, int end, string? expected)
    {
        if (expected is null)
            SetsFlag(ErrorCodes.VM2031_StringPositionOutOfRange, OpCodes.StrSub, Text("abcdef"), Number(start), Number(end));
        else
            Assert.Equal(Text(expected), Result(OpCodes.StrSub, Text("abcdef"), Number(start), Number(end)));
    }

    [Fact]
    public void Positions_CanBeConstants()
    {
        var executor = TestExecutor.Create(Args.Build("strings", [Text("abcdef"), Number(1), Number(3)],
            I(OpCodes.Load, Args.Mem(0), Args.Const(0)),
            I(OpCodes.StrSub, Args.Mem(1), Args.Mem(0), Args.Const(1), Args.Const(2)),
            I(OpCodes.StrChar, Args.Mem(2), Args.Mem(0), Args.Const(2)),
            I(OpCodes.StrCreate, Args.Mem(3), Args.Const(2))));

        Assert.True(executor.ExecuteScript());
        Assert.Equal([Text("bc"), Number('d'), Text("   ")], Enumerable.Range(1, 3).Select(executor.GetValueInMemory));
    }

    [Fact]
    public void WrongPosition_KeepsTheOldValue()
    {
        var executor = TestExecutor.Create(Args.Build("strings", [Text("abc"), Number(9)],
            I(OpCodes.Load, Args.Mem(0), Args.Const(0)),
            I(OpCodes.StrChar, Args.Mem(0), Args.Mem(0), Args.Const(1)),
            I(OpCodes.GetError, Args.Mem(1))));

        Assert.True(executor.ExecuteScript());
        Assert.Equal([Text("abc"), Number(2031)], Enumerable.Range(0, 2).Select(executor.GetValueInMemory));
        Assert.Null(executor.PendingError);
    }

    [Theory]
    [InlineData("abcabc", "bc", 1)]
    [InlineData("abc", "abc", 0)]
    [InlineData("abc", "abcd", -1)]
    [InlineData("abc", "B", -1)]
    [InlineData("abc", "", 0)]
    [InlineData("", "", 0)]
    [InlineData("", "a", -1)]
    [InlineData(EMOJI, "b", 3)]
    [InlineData("stra\u00dfe", "ss", -1)] // The rules of a language would find it.
    public void StrFind_GivesTheFirstPosition(string text, string searched, int position)
        => Assert.Equal(Number(position), Result(OpCodes.StrFind, Text(text), Text(searched)));

    [Fact]
    public void StrFind_AgreesWithDotNetForLongTexts()
    {
        var random = new Random(1);
        for (var i = 0; i < 300; i++)
        {
            // Two letters, so that parts of the searched text repeat.
            var text = string.Concat(Enumerable.Range(0, 1000).Select(_ => random.Next(8) == 0 ? 'b' : 'a'));
            var start = random.Next(800);
            var searched = text.Substring(start, random.Next(60, 200));
            if (i % 3 == 0)
                searched = searched[..^1] + "c";
            else if (i % 3 == 1)
                text = searched[..^1] + text;

            Assert.Equal(Number(text.IndexOf(searched, StringComparison.Ordinal)), Result(OpCodes.StrFind, Text(text), Text(searched)));
        }
    }

    [Fact(Timeout = 30_000)]
    public Task StrFind_IsFastForTheWorstCase() => Task.Run(() =>
    {
        // A simple search would compare 4,000,000 times 2,000,000 characters.
        var searched = new string('a', 2_000_000) + "b" + new string('a', 2_000_000);
        var executor = Run(OpCodes.StrFind, [Text(new string('a', 8_000_000)), Text(searched)]);

        Assert.Null(executor.LastError);
        Assert.Equal(Number(-1), executor.GetValueInMemory(0));
        // The table of the search is not charged any more.
        Assert.Equal(PAGE + 24 + 16_000_000 + 24 + 8_000_002, executor.UsedMemory);
    });

    [Fact]
    public void StrAppend_ChangesOnlyItsSlot()
    {
        var executor = TestExecutor.Create(Args.Build("strings", [Text("ab"), Text("")],
            I(OpCodes.Load, Args.Mem(0), Args.Const(0)), I(OpCodes.Load, Args.Mem(1), Args.Mem(0)),
            I(OpCodes.StrAppend, Args.Mem(0), Args.Mem(1)), I(OpCodes.StrAppend, Args.Mem(0), Args.Mem(0)),
            I(OpCodes.Load, Args.Mem(2), Args.Const(1)), I(OpCodes.StrAppend, Args.Mem(0), Args.Mem(2))));

        Assert.True(executor.ExecuteScript());
        Assert.Equal([Text("abababab"), Text("ab")], Enumerable.Range(0, 2).Select(executor.GetValueInMemory));
        Assert.Equal(PAGE + (24 + 16) + (24 + 4) + 24, executor.UsedMemory);
    }

    [Fact]
    public void DoublingAString_StopsAtTheLimitBeforeItIsCreated()
    {
        var executor = TestExecutor.Create(Args.Build("strings", [Text("a")],
            I(OpCodes.Load, Args.Mem(0), Args.Const(0)),
            I(OpCodes.StrAppend, Args.Mem(0), Args.Mem(0)), I(OpCodes.Jmp, Args.Label(1))));

        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.False(executor.ExecuteScript());
        Assert.Equal(ErrorCodes.VM2024_MemoryLimitExceeded, executor.LastError!.Code);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 140_000_000);
        Assert.InRange(executor.UsedMemory, 32_000_000, 64 * 1024 * 1024);
    }

    [Fact]
    public void StrCreate_MakesSpaces()
    {
        Assert.Equal(Text("   "), Result(OpCodes.StrCreate, Number(3)));
        Assert.Equal(Text(""), Result(OpCodes.StrCreate, Number(0)));
        Fails(ErrorCodes.VM2012_InstructionArgumentIsOutOfRange, OpCodes.StrCreate, Number(-1));
        Fails(WRONG_KIND, OpCodes.StrCreate, Text("3"));

        foreach (var length in (BigInteger[])[40_000_000, int.MaxValue, BigInteger.One << 70])
            Fails(ErrorCodes.VM2024_MemoryLimitExceeded, OpCodes.StrCreate, Number(length));
    }

    [Theory]
    [InlineData("a", "a", OpCodes.Jeq)]
    [InlineData("", "", OpCodes.Jeq)]
    [InlineData("a", "b", OpCodes.Jls)]
    [InlineData("b", "a", OpCodes.Jgr)]
    [InlineData("a", "ab", OpCodes.Jls)]
    [InlineData("", "a", OpCodes.Jls)]
    [InlineData("Z", "a", OpCodes.Jls)] // Most languages put Z behind a.
    [InlineData("\u00e9", "f", OpCodes.Jgr)] // And this one before f.
    [InlineData("\ud83d\ude00", "\uffff", OpCodes.Jls)]
    public void StrCmp_ComparesCodes(string left, string right, OpCodes expected)
    {
        foreach (var jump in (OpCodes[])[OpCodes.Jeq, OpCodes.Jls, OpCodes.Jgr])
        {
            var executor = TestExecutor.Create(Args.Build("strings", [Text(left), Text(right), Number(1)],
                I(OpCodes.Load, Args.Mem(0), Args.Const(0)), I(OpCodes.Load, Args.Mem(1), Args.Const(1)),
                I(OpCodes.StrCmp, Args.Mem(0), Args.Mem(1)), I(jump, Args.Label(5)),
                I(OpCodes.Exit, Args.Const(2)), Args.Ret));

            Assert.True(executor.ExecuteScript());
            Assert.Equal(jump == expected ? 0 : 1, executor.GetExitCode());
        }
    }

    [Theory]
    [InlineData("0", "0", VMValueKind.Integer)]
    [InlineData("-0", "0", VMValueKind.Integer)]
    [InlineData("+3", "3", VMValueKind.Integer)]
    [InlineData("-12", "-12", VMValueKind.Integer)]
    [InlineData("007", "7", VMValueKind.Integer)]
    [InlineData("9223372036854775808", "9223372036854775808", VMValueKind.Integer)]
    [InlineData("1.50", "1.50", VMValueKind.Float)]
    [InlineData("-0.5", "-0.5", VMValueKind.Float)]
    [InlineData("+00.5", "0.5", VMValueKind.Float)]
    public void StrNum_ReadsNumbers(string text, string expected, VMValueKind kind)
    {
        var result = Result(OpCodes.StrNum, Text(text));

        Assert.Equal((kind, expected), (result.Kind, result.ToString()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("-")]
    [InlineData("+-1")]
    [InlineData(" 1")]
    [InlineData("1 ")]
    [InlineData("1\n")]
    [InlineData(".5")]
    [InlineData("5.")]
    [InlineData(".")]
    [InlineData("1.2.3")]
    [InlineData("1.-2")]
    [InlineData("1e3")]
    [InlineData("1,000")]
    [InlineData("0x10")]
    [InlineData("abc")]
    [InlineData("\u0661")] // An Arabic digit.
    [InlineData("1\0")]
    [InlineData("99999999999999999999999999999.5")] // Above the largest float.
    public void StrNum_RefusesOtherTexts(string text) => SetsFlag(ErrorCodes.VM2032_TextIsNotANumber, OpCodes.StrNum, Text(text));

    [Fact]
    public void StrNum_ChecksTheSizeBeforeParsing()
    {
        Fails(ErrorCodes.VM2017_IntegerTooLarge, OpCodes.StrNum, Text(new string('9', 5_000_000)));
        Fails(ErrorCodes.VM2017_IntegerTooLarge, OpCodes.StrNum, Text("-" + new string('9', 19_729)));
        Assert.Equal(Number(-1), Result(OpCodes.StrNum, Text("-" + new string('0', 5_000_000) + "1")));
    }

    [Fact]
    public void NumStr_IsTheReverse()
    {
        VMValue[] numbers =
        [
            Number(0), Number(-5), Number(BigInteger.Pow(10, 60)), VMValue.FromFloat(1.50m), VMValue.FromFloat(-0.0001m),
            VMValue.FromFloat(decimal.MaxValue), VMValue.FromFloat(2.0m)
        ];
        foreach (var number in numbers)
        {
            var text = Result(OpCodes.NumStr, number);
            Assert.Equal(Text(number.ToString()), text);
            // A float without a point in its text comes back as an integer.
            if (number.IsInteger || text.AsString().Contains('.'))
                Assert.Equal(number, Result(OpCodes.StrNum, text));
        }
    }

    [Theory]
    [InlineData(OpCodes.StrFree)]
    [InlineData(OpCodes.Free)]
    public void StrFree_EmptiesTheSlot(OpCodes code)
    {
        var executor = TestExecutor.Create(Args.Build("strings", [Text("ab")],
            I(OpCodes.Load, Args.Mem(0), Args.Const(0)), I(code, Args.Mem(0))));

        Assert.True(executor.ExecuteScript());
        Assert.True(executor.GetValueInMemory(0).IsUndefined);
        Assert.Equal(PAGE, executor.UsedMemory);
    }

    [Fact]
    public void OtherKinds_StopTheScript()
    {
        foreach (var other in (VMValue[])[Number(1), VMValue.FromFloat(1), VMValue.Undefined])
        {
            Fails(WRONG_KIND, OpCodes.StrLen, other);
            Fails(WRONG_KIND, OpCodes.StrNum, other);
            Fails(WRONG_KIND, OpCodes.StrChar, other, Number(0));
            Fails(WRONG_KIND, OpCodes.StrSub, other, Number(0), Number(0));
            Fails(WRONG_KIND, OpCodes.StrFind, other, Text("a"));
            Fails(WRONG_KIND, OpCodes.StrFind, Text("a"), other);

            foreach (var code in (OpCodes[])[OpCodes.StrAppend, OpCodes.StrCmp])
            foreach (var (left, right) in ((VMValue, VMValue)[])[(Text("a"), other), (other, Text("a"))])
            {
                var executor = TestExecutor.Create(Args.Build("strings", [left, right],
                    I(OpCodes.Load, Args.Mem(0), Args.Const(0)), I(OpCodes.Load, Args.Mem(1), Args.Const(1)),
                    I(code, Args.Mem(0), Args.Mem(1))));
                Assert.False(executor.ExecuteScript());
                Assert.Equal(WRONG_KIND, executor.LastError!.Code);
            }

            var free = TestExecutor.Create(Args.Build("strings", [other],
                I(OpCodes.Load, Args.Mem(0), Args.Const(0)), I(OpCodes.StrFree, Args.Mem(0))));
            Assert.False(free.ExecuteScript());
            Assert.Equal(WRONG_KIND, free.LastError!.Code);
        }

        foreach (var position in (VMValue[])[Text("0"), VMValue.FromFloat(0), VMValue.Undefined])
        {
            Fails(WRONG_KIND, OpCodes.StrChar, Text("a"), position);
            Fails(WRONG_KIND, OpCodes.StrSub, Text("a"), position, Number(0));
            // Also when the other position would only set the flag.
            Fails(WRONG_KIND, OpCodes.StrSub, Text("a"), Number(9), position);
        }

        Fails(WRONG_KIND, OpCodes.NumStr, Text("1"));
        Fails(WRONG_KIND, OpCodes.NumStr, VMValue.Undefined);
    }

    [Fact]
    public void Validator_ChecksStrings()
    {
        ScriptValidationErrorCode Problem(VMValue constant, params ScriptInstruction[] instructions)
            => Assert.Single(ScriptValidator.Validate(Args.Build("strings", [constant], instructions)).Errors).Code;

        ScriptInstruction[] uses =
        [
            I(OpCodes.StrCreate, Args.Mem(0), Args.Const(0)), I(OpCodes.StrChar, Args.Mem(0), Args.Mem(1), Args.Const(0)),
            I(OpCodes.StrSub, Args.Mem(0), Args.Mem(1), Args.Const(0), Args.Mem(2)),
            I(OpCodes.StrSub, Args.Mem(0), Args.Mem(1), Args.Mem(2), Args.Const(0))
        ];
        foreach (var use in uses)
        {
            Assert.Equal(ScriptValidationErrorCode.InvalidConstantValue, Problem(Number(-1), use));
            Assert.Equal(ScriptValidationErrorCode.InvalidConstantKind, Problem(Text("1"), use));
        }

        var five = Enumerable.Repeat(Args.Mem(0), 5).ToArray();
        Assert.Equal(ScriptValidationErrorCode.ArgumentCountMismatch, Problem(Number(0), I(OpCodes.StrSub, five)));
        Assert.Equal(ScriptValidationErrorCode.MissingComparison,
            Problem(Number(0), I(OpCodes.StrLen, Args.Mem(0), Args.Mem(1)), I(OpCodes.Jeq, Args.Label(0))));
    }
}
