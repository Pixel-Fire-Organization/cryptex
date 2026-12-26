using System.Numerics;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Execution.Scripts.Validation;
using Cryptex.Test.LoadersTest;

namespace Cryptex.Test;

[Collection(ErrorOutput.NAME)]
public sealed class MemoryLimitTest
{
    private const int PAGE = 1024 * 48;
    private const int OVERHEAD = 24;

    private static readonly ExecutorLimits s_small = new() { MaxIntegerSize = 100 };

    private static ScriptInstruction Load(int slot, int constant) => new(OpCodes.Load, [Args.Mem(slot), Args.Const(constant)]);

    private static VMValue Text(int length) => VMValue.FromString(new string('x', length));

    // Runs the last instruction again and again.
    private static Executor Loop(ExecutorLimits? limits, VMValue start, ScriptInstruction instruction) =>
        TestExecutor.Create(Args.Build("loop", [start, VMValue.FromInteger(1), VMValue.FromInteger(int.MaxValue)],
            Load(0, 0), Load(1, 1), instruction, new ScriptInstruction(OpCodes.Jmp, [Args.Label(2)])), limits);

    private static void AssertFails(Executor executor, ErrorCodes code)
    {
        Assert.False(executor.ExecuteScript());
        Assert.Equal(code, executor.LastError!.Code);
    }

    public static TheoryData<OpCodes, bool> Growing() => new()
    {
        { OpCodes.Mul, false }, { OpCodes.MulImm, true }, { OpCodes.Add, false },
        { OpCodes.Shl, true }, { OpCodes.ShlMem, false }
    };

    [Theory]
    [MemberData(nameof(Growing))]
    public void IntegerThatGrowsWithoutEnd_StopsTheScript(OpCodes code, bool immediate)
    {
        var second = immediate ? Args.Const(code is OpCodes.MulImm ? 0 : 1) : Args.Mem(code is OpCodes.ShlMem ? 1 : 0);

        foreach (var start in (int[])[3, -3])
        foreach (var limits in (ExecutorLimits?[])[null, s_small])
        {
            var executor = Loop(limits, VMValue.FromInteger(start), new ScriptInstruction(code, [Args.Mem(0), second]));

            AssertFails(executor, ErrorCodes.VM2017_IntegerTooLarge);
            var size = executor.GetValueInMemory(0).AsInteger().GetByteCount();
            var maximum = (limits ?? ExecutorLimits.Default).MaxIntegerSize;
            Assert.InRange(size, maximum / 2 - 1, maximum);
        }
    }

    public static TheoryData<OpCodes, BigInteger, BigInteger> TooLarge()
    {
        var largest = (BigInteger.One << (100 * 8 - 1)) - 1;
        return new TheoryData<OpCodes, BigInteger, BigInteger>
        {
            { OpCodes.Add, largest, 1 }, { OpCodes.Sub, -largest, 2 }, { OpCodes.Mul, largest, 2 },
            { OpCodes.Mul, largest, -2 }, { OpCodes.ShlMem, largest, 1 }, { OpCodes.ShlMem, 1, int.MaxValue }
        };
    }

    [Theory]
    [MemberData(nameof(TooLarge))]
    public void ResultAboveTheIntegerLimit_ChangesNothing(OpCodes code, BigInteger left, BigInteger right)
    {
        var executor = TestExecutor.Create(Args.Build("limit", [VMValue.FromInteger(left), VMValue.FromInteger(right)],
            Load(0, 0), Load(1, 1), new ScriptInstruction(code, [Args.Mem(0), Args.Mem(1)])), s_small);

        AssertFails(executor, ErrorCodes.VM2017_IntegerTooLarge);
        Assert.Equal(VMValue.FromInteger(left), executor.GetValueInMemory(0));
    }

    [Fact]
    public void ZeroCanBeShiftedAndMultiplied()
    {
        var executor = TestExecutor.Create(Args.Build("zero",
            [VMValue.FromInteger(0), VMValue.FromInteger(int.MaxValue), VMValue.FromInteger((BigInteger.One << 799) - 1)],
            Load(0, 0), new ScriptInstruction(OpCodes.Shl, [Args.Mem(0), Args.Const(1)]),
            new ScriptInstruction(OpCodes.MulImm, [Args.Mem(0), Args.Const(2)])), s_small);

        Assert.True(executor.ExecuteScript());
        Assert.Equal(VMValue.FromInteger(0), executor.GetValueInMemory(0));
    }

    [Fact]
    public void Charge_FollowsTheContent()
    {
        var large = VMValue.FromInteger(BigInteger.One << 80);
        VMValue[] constants = [Text(100), large, VMValue.FromInteger(int.MinValue + 1), VMValue.FromFloat(1.5m)];
        const int TEXT = OVERHEAD + 200;

        Assert.Equal(0, Used());
        Assert.Equal(PAGE, Used(Load(0, 2), Load(1, 3)));
        Assert.Equal(PAGE + TEXT, Used(Load(0, 0)));
        Assert.Equal(PAGE + OVERHEAD + 11, Used(Load(0, 1)));
        // Copies are charged in full.
        Assert.Equal(PAGE + 2 * TEXT, Used(Load(0, 0), new ScriptInstruction(OpCodes.Load, [Args.Mem(1), Args.Mem(0)])));
        // Replaced, emptied by free, and emptied by loading an empty slot.
        Assert.Equal(PAGE, Used(Load(0, 0), Load(0, 2)));
        Assert.Equal(PAGE, Used(Load(0, 0), new ScriptInstruction(OpCodes.Free, [Args.Mem(0)])));
        Assert.Equal(PAGE, Used(Load(0, 0), new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Mem(5)])));
        // All pages up to the slot.
        Assert.Equal(3 * PAGE, Used(Load(2048, 2)));

        long Used(params ScriptInstruction[] instructions)
        {
            var executor = TestExecutor.Create(Args.Build("used", constants, instructions));
            Assert.True(executor.ExecuteScript());
            Assert.True(executor.ExecuteScript()); // A second run does not add to the first.
            return executor.UsedMemory;
        }
    }

    [Fact]
    public void MemoryLimit_BelongsToTheExecutor()
    {
        var script = Args.Build("limit", [Text(100)], Load(0, 0), Load(1, 0));
        var enough = new ExecutorLimits { MaxMemory = PAGE + 2 * (OVERHEAD + 200) };

        Assert.True(TestExecutor.Create(script, enough).ExecuteScript());
        var tooSmall = TestExecutor.Create(script, enough with { MaxMemory = enough.MaxMemory - 1 });
        AssertFails(tooSmall, ErrorCodes.VM2024_MemoryLimitExceeded);
        Assert.Equal(Text(100), tooSmall.GetValueInMemory(0));
        Assert.Equal(VMValue.Undefined, tooSmall.GetValueInMemory(1));
        AssertFails(TestExecutor.Create(script, enough with { MaxMemory = PAGE - 1 }), ErrorCodes.VM2024_MemoryLimitExceeded);
    }

    [Fact]
    public void PagesAreRefusedBeforeTheyAreAllocated()
    {
        var limits = new ExecutorLimits { HighestSlot = int.MaxValue, MaxMemory = PAGE };
        var executor = TestExecutor.Create(Args.Build("page", [VMValue.FromInteger(1)], Load(int.MaxValue, 0)), limits);
        var before = GC.GetAllocatedBytesForCurrentThread();

        AssertFails(executor, ErrorCodes.VM2024_MemoryLimitExceeded);

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1_000_000);
        Assert.Equal(0, executor.UsedMemory);
    }

    [Theory]
    [InlineData("abc\ndef", "abc")]
    [InlineData("abc\r\ndef", "abc")]
    [InlineData("abc", "abc")]
    [InlineData("", "")]
    [InlineData("\r\n", "")]
    [InlineData("0123456789\r\n", "0123456789")]
    [InlineData("0123456789a\r\n", null)]
    [InlineData("0123456789a", null)]
    public void ReadLine_StopsAtTheLimit(string input, string? expected)
    {
        var limits = new ExecutorLimits { MaxMemory = PAGE + OVERHEAD + 20 };
        // Fills the page first, so that the rest of the limit is left for the text.
        var executor = TestExecutor.Create(Args.Build("line", [VMValue.FromInteger(1)],
            Load(1, 0), new ScriptInstruction(OpCodes.ReadLine, [Args.Mem(0)])), limits);

        WithInput(input, () =>
        {
            if (expected is null)
                AssertFails(executor, ErrorCodes.VM2024_MemoryLimitExceeded);
            else
                Assert.True(executor.ExecuteScript());
        });
        Assert.Equal(expected is null ? VMValue.Undefined : VMValue.FromString(expected), executor.GetValueInMemory(0));
    }

    [Fact]
    public void EndlessInput_StopsTheScript()
    {
        foreach (var (code, error) in ((OpCodes, ErrorCodes)[])
                 [(OpCodes.ReadLine, ErrorCodes.VM2024_MemoryLimitExceeded), (OpCodes.Read, ErrorCodes.VM2017_IntegerTooLarge)])
        {
            var executor = TestExecutor.Create(
                Args.Build("endless", [], new ScriptInstruction(code, [Args.Mem(0)])), new ExecutorLimits { MaxMemory = 1_000_000 });

            var original = Console.In;
            Console.SetIn(new EndlessReader());
            try
            {
                AssertFails(executor, error);
            }
            finally
            {
                Console.SetIn(original);
            }
        }
    }

    [Fact]
    public void IntegerConstantAboveTheLimit_IsRefused()
    {
        var script = Args.Build("constant", [VMValue.FromInteger(1), VMValue.FromInteger(BigInteger.One << 799)]);

        Assert.True(ScriptValidator.Validate(script).IsValid);
        Assert.Equal(ScriptValidationErrorCode.InvalidConstantValue,
            Assert.Single(ScriptValidator.Validate(script, s_small).Errors).Code);
    }

    [Fact]
    public void HugeIntegerInAFile_IsRefusedWithoutParsingIt()
    {
        var digits = new string('7', 10_000_000);
        var data = FileBytes.FromJson(
            $$"""{"Script":{"EntryPoint":0,"Chunks":[{"Instructions":[]}]},"Constants":[{"Kind":1,"Value":"{{digits}}"}]}""");

        Assert.Null(ScriptLoader.LoadAndValidate(data, out var result, FileBytes.AllowDebug));
        Assert.Contains("10000000 characters", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public void LargestIntegerOfAFile_Loads()
    {
        var largest = -(BigInteger.One << (ExecutorLimits.DEFAULT_MAX_INTEGER_SIZE * 8 - 1)) + 1;
        var data = ScriptLoader.Save(Args.Build("largest", [VMValue.FromInteger(largest)], Load(0, 0)));

        var script = ScriptLoader.Load(data, FileBytes.AllowDebug);

        var executor = new Executor(script!);
        Assert.True(executor.ExecuteScript());
        Assert.Equal(largest, executor.GetValueInMemory(0).AsInteger());
    }

    [Fact]
    public void ImpossibleLimits_AreRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExecutorLimits { MaxMemory = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExecutorLimits { MaxIntegerSize = 7 });
    }

    private static void WithInput(string input, Action action)
    {
        var original = Console.In;
        Console.SetIn(new StringReader(input));
        try
        {
            action();
        }
        finally
        {
            Console.SetIn(original);
        }
    }

    private sealed class EndlessReader : TextReader
    {
        public override int Read() => '1';
    }
}
