using System.Numerics;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Execution.Scripts.Validation;
using Cryptex.VM.Hooks;

namespace Cryptex.Test;

public sealed class ArrayTest
{
    private const long PAGE = 1024 * 40;

    // Constant 0 to 9 are the integers 0 to 9.
    private static readonly VMValue[] s_constants =
    [
        .. Enumerable.Range(0, 10).Select(i => VMValue.FromInteger(i)),
        VMValue.FromString("text"), VMValue.FromFloat(1.5m), VMValue.FromInteger(BigInteger.One << 70),
        VMValue.FromInteger(1_000_000), VMValue.FromInteger(-1)
    ];

    private const int TEXT = 10;
    private const int FLOAT = 11;
    private const int HUGE = 12;
    private const int MILLION = 13;
    private const int MINUS_ONE = 14;

    private static ScriptInstruction I(OpCodes code, params ScriptInstructionArgument[] args) => new(code, args);
    private static ScriptInstruction Load(int slot, int constant) => I(OpCodes.Load, Args.Mem(slot), Args.Const(constant));
    private static ScriptInstruction Copy(int slot, int source) => I(OpCodes.Load, Args.Mem(slot), Args.Mem(source));
    private static ScriptInstruction Create(int slot, int length) => I(OpCodes.ArrCreate, Args.Mem(slot), Args.Const(length));
    private static ScriptInstruction Get(int slot, int array, int index) => I(OpCodes.ArrAccess, Args.Mem(slot), Args.Mem(array), Args.Const(index));
    private static ScriptInstruction Set(int slot, int array, int index) => I(OpCodes.ArrSet, Args.Mem(slot), Args.Mem(array), Args.Const(index));
    private static ScriptInstruction Free(int slot) => I(OpCodes.Free, Args.Mem(slot));

    private static long Bytes(int length) => 64 + length * 40L;

    private static Executor Run(params ScriptInstruction[] instructions) => Run([Args.Chunk("main", instructions)]);

    private static Executor Run(ScriptChunk[] chunks)
    {
        var executor = TestExecutor.Create(new Script("arrays", chunks, s_constants));
        Assert.True(executor.ExecuteScript(), executor.LastError?.ToString());
        return executor;
    }

    private static void Fails(ErrorCodes code, params ScriptInstruction[] instructions)
    {
        var executor = TestExecutor.Create(Args.Build("arrays", s_constants, instructions));
        Assert.False(executor.ExecuteScript());
        Assert.Equal(code, executor.LastError!.Code);
        Assert.Equal(instructions.Length - 1, executor.LastError.InstructionIndex);
    }

    [Fact]
    public void Script_FillsAnArrayAndAddsItUp()
    {
        // for (i = 0; i < 9; i++) a[i] = i;  for (i = 0; i < a.length; i++) sum += a[i];
        var executor = Run(
            Create(0, 9), Load(1, 0), I(OpCodes.ArrLen, Args.Mem(2), Args.Mem(0)), Load(3, 0),
            I(OpCodes.ArrSet, Args.Mem(1), Args.Mem(0), Args.Mem(1)), I(OpCodes.Inc, Args.Mem(1)),
            I(OpCodes.Cmp, Args.Mem(1), Args.Mem(2)), I(OpCodes.Jls, Args.Label(4)),
            Load(1, 0),
            I(OpCodes.ArrAccess, Args.Mem(4), Args.Mem(0), Args.Mem(1)), I(OpCodes.Add, Args.Mem(3), Args.Mem(4)),
            I(OpCodes.Inc, Args.Mem(1)), I(OpCodes.Cmp, Args.Mem(1), Args.Mem(2)), I(OpCodes.Jls, Args.Label(9)));

        Assert.Equal(VMValue.FromInteger(36), executor.GetValueInMemory(3));
    }

    [Fact]
    public void NewElements_AreEmpty()
    {
        var executor = Run(Create(0, 2), Load(1, 5), Get(1, 0, 1));

        Assert.True(executor.GetValueInMemory(1).IsUndefined);
        Assert.Equal([VMValue.Undefined, VMValue.Undefined], executor.GetValueInMemory(0).AsArray());
        Assert.Empty(Run(Create(0, 0)).GetValueInMemory(0).AsArray());
    }

    [Fact]
    public void Load_SharesTheArray()
    {
        var executor = Run(Create(0, 2), Copy(1, 0), Load(2, 5), Set(2, 1, 0), Get(3, 0, 0));

        Assert.Equal(VMValue.FromInteger(5), executor.GetValueInMemory(3));
        Assert.Equal(executor.GetValueInMemory(0), executor.GetValueInMemory(1));
        Assert.Equal(executor.GetValueInMemory(0).GetHashCode(), executor.GetValueInMemory(1).GetHashCode());
        Assert.Equal(PAGE + Bytes(2), executor.UsedMemory);
    }

    [Fact]
    public void ArraysWithTheSameElements_AreDifferent()
    {
        var executor = Run(Create(0, 1), Create(1, 1));

        Assert.NotEqual(executor.GetValueInMemory(0), executor.GetValueInMemory(1));
    }

    [Theory]
    [InlineData(OpCodes.ArrFree)]
    [InlineData(OpCodes.Free)]
    public void Free_LeavesTheArrayToOtherSlots(OpCodes free)
    {
        var instructions = new List<ScriptInstruction> { Create(0, 2), Load(2, 5), Set(2, 0, 0), Copy(1, 0), I(free, Args.Mem(0)), Get(3, 1, 0) };
        var executor = Run([.. instructions]);
        Assert.True(executor.GetValueInMemory(0).IsUndefined);
        Assert.Equal(VMValue.FromInteger(5), executor.GetValueInMemory(3));
        Assert.Equal(PAGE + Bytes(2), executor.UsedMemory);

        instructions.Add(I(free, Args.Mem(1)));
        Assert.Equal(PAGE, Run([.. instructions]).UsedMemory);
    }

    [Fact]
    public void OneArray_HoldsOneKind()
    {
        foreach (var (first, second) in ((int, int)[])[(1, TEXT), (1, FLOAT), (TEXT, 1), (FLOAT, TEXT)])
            Fails(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation,
                Create(0, 2), Load(1, first), Set(1, 0, 0), Load(1, second), Set(1, 0, 1));

        // The kind stays when the elements are emptied.
        Fails(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation,
            Create(0, 2), Load(1, 1), Set(1, 0, 0), Set(9, 0, 0), Load(1, TEXT), Set(1, 0, 1));
        Fails(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation,
            Create(0, 2), Load(1, 1), Set(1, 0, 0), Set(0, 0, 1));

        // Small and large integers are one kind.
        Assert.Equal("[1, 1180591620717411303424]",
            Run(Create(0, 2), Load(1, 1), Set(1, 0, 0), Load(1, HUGE), Set(1, 0, 1)).GetValueInMemory(0).ToString());
    }

    [Fact]
    public void StoringAnEmptySlot_EmptiesTheElement()
    {
        var executor = Run(Create(0, 1), Load(1, TEXT), Set(1, 0, 0), Free(1), Set(1, 0, 0));

        Assert.True(Assert.Single(executor.GetValueInMemory(0).AsArray()).IsUndefined);
        Assert.Equal(PAGE + Bytes(1), executor.UsedMemory);
    }

    [Fact]
    public void WrongIndexes_StopTheScript()
    {
        foreach (var code in (OpCodes[])[OpCodes.ArrAccess, OpCodes.ArrSet])
        {
            foreach (var index in (int[])[3, 9, HUGE])
                Fails(ErrorCodes.VM2030_ArrayIndexOutOfRange, Create(0, 3), I(code, Args.Mem(1), Args.Mem(0), Args.Const(index)));

            Fails(ErrorCodes.VM2030_ArrayIndexOutOfRange,
                Create(0, 3), Load(1, 0), I(OpCodes.Dec, Args.Mem(1)), I(code, Args.Mem(2), Args.Mem(0), Args.Mem(1)));
            Fails(ErrorCodes.VM2030_ArrayIndexOutOfRange, Create(0, 0), I(code, Args.Mem(1), Args.Mem(0), Args.Const(0)));
            Fails(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation,
                Create(0, 3), I(code, Args.Mem(2), Args.Mem(0), Args.Mem(1)));
            Fails(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation,
                Create(0, 3), Load(1, FLOAT), I(code, Args.Mem(2), Args.Mem(0), Args.Mem(1)));
        }
    }

    [Fact]
    public void WrongLengths_StopTheScript()
    {
        Fails(ErrorCodes.VM2012_InstructionArgumentIsOutOfRange,
            Load(1, MINUS_ONE), I(OpCodes.ArrCreate, Args.Mem(0), Args.Mem(1)));
        Fails(ErrorCodes.VM2024_MemoryLimitExceeded, Create(0, HUGE));
        Fails(ErrorCodes.VM2024_MemoryLimitExceeded, Create(0, MILLION), Create(1, MILLION));
        Fails(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation, I(OpCodes.ArrCreate, Args.Mem(0), Args.Mem(1)));
        Fails(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation,
            Load(1, FLOAT), I(OpCodes.ArrCreate, Args.Mem(0), Args.Mem(1)));
    }

    [Fact]
    public void OtherValues_AreNotArrays()
    {
        foreach (var constant in (int[])[1, TEXT, FLOAT])
        {
            const ErrorCodes ERROR = ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation;
            Fails(ERROR, Load(0, constant), Get(1, 0, 0));
            Fails(ERROR, Load(0, constant), Set(1, 0, 0));
            Fails(ERROR, Load(0, constant), I(OpCodes.ArrLen, Args.Mem(1), Args.Mem(0)));
            Fails(ERROR, Load(0, constant), I(OpCodes.ArrFree, Args.Mem(0)));
        }

        Fails(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation, I(OpCodes.ArrFree, Args.Mem(0)));
        Fails(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation, Create(0, 1), I(OpCodes.Inc, Args.Mem(0)));
        Fails(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation,
            Create(0, 1), Create(1, 1), I(OpCodes.Cmp, Args.Mem(0), Args.Mem(1)));
    }

    [Fact]
    public void Validator_ChecksConstants()
    {
        ScriptValidationErrorCode Problem(params ScriptInstruction[] instructions)
            => Assert.Single(ScriptValidator.Validate(Args.Build("arrays", s_constants, instructions)).Errors).Code;

        Assert.Equal(ScriptValidationErrorCode.InvalidConstantValue, Problem(Create(0, MINUS_ONE)));
        Assert.Equal(ScriptValidationErrorCode.InvalidConstantValue, Problem(Get(0, 0, MINUS_ONE)));
        Assert.Equal(ScriptValidationErrorCode.InvalidConstantValue, Problem(Set(0, 0, MINUS_ONE)));
        Assert.Equal(ScriptValidationErrorCode.InvalidConstantKind, Problem(Create(0, TEXT)));
        Assert.Equal(ScriptValidationErrorCode.InvalidConstantKind, Problem(Get(0, 0, FLOAT)));
        Assert.Equal(ScriptValidationErrorCode.InvalidConstantKind, Problem(Set(0, 0, FLOAT)));

        var script = Args.Build("arrays", [VMValue.FromArray(VMValue.FromInteger(1))]);
        Assert.Equal(ScriptValidationErrorCode.InvalidConstantKind, Assert.Single(ScriptValidator.Validate(script).Errors).Code);
    }

    [Fact]
    public void NestedArrays_AreReleasedWithTheOuterOne()
    {
        // The table holds one row twice, and slot 1 holds it too.
        var table = new[] { Create(0, 2), Create(1, 3), Load(2, TEXT), Set(2, 1, 0), Set(1, 0, 0), Set(1, 0, 1) };
        var executor = Run([.. table, Get(3, 0, 1), Get(4, 3, 0)]);
        Assert.Equal(VMValue.FromString("text"), executor.GetValueInMemory(4));
        Assert.Equal("[array(3), array(3)]", executor.GetValueInMemory(0).ToString());

        const long TEXT_BYTES = 24 + 8;
        Assert.Equal(PAGE + Bytes(2) + Bytes(3) + 2 * TEXT_BYTES, Run([.. table, Free(1)]).UsedMemory);
        Assert.Equal(PAGE + Bytes(3) + 2 * TEXT_BYTES, Run([.. table, Free(0)]).UsedMemory);
        Assert.Equal(PAGE + TEXT_BYTES, Run([.. table, Free(0), Free(1)]).UsedMemory);
        Assert.Equal(PAGE + TEXT_BYTES, Run([.. table, Free(1), Free(0)]).UsedMemory);
    }

    [Fact]
    public void AnElement_CanReplaceItsOwnArray()
    {
        var executor = Run(Create(0, 1), Create(1, 1), Load(2, 7), Set(2, 1, 0), Set(1, 0, 0), Free(1), Get(0, 0, 0), Get(3, 0, 0));

        Assert.Equal(VMValue.FromInteger(7), executor.GetValueInMemory(3));
        Assert.Equal(PAGE + Bytes(1), executor.UsedMemory);
    }

    [Fact]
    public void ArrayThatContainsItself_CanBePrintedAndStaysChargedUntilTheEnd()
    {
        List<string> lines = [];
        var script = Args.Build("arrays", s_constants, Create(0, 2), Set(0, 0, 0), I(OpCodes.Print, Args.Mem(0)), Free(0));
        var executor = TestExecutor.Create(script, console: new ScriptConsole { Output = lines.Add });

        Assert.True(executor.ExecuteScript());
        Assert.Equal(["[array(2), ]"], lines);
        Assert.Equal(PAGE + Bytes(2), executor.UsedMemory);
        Assert.True(executor.ExecuteScript());
        Assert.Equal(PAGE + Bytes(2), executor.UsedMemory);
    }

    [Fact]
    public void DeepNesting_DoesNotOverflowTheStack()
    {
        // Each round puts the array into a new one: 300,000 levels, released by one instruction.
        var script = new Script("deep",
        [
            Args.Chunk("main",
            [
                Load(2, 0), Load(3, 1), Create(0, 2),
                Create(1, 2), Set(0, 1, 0), Copy(0, 1),
                I(OpCodes.Inc, Args.Mem(2)), I(OpCodes.Cmp, Args.Mem(2), Args.Mem(3)), I(OpCodes.Jls, Args.Label(3)),
                Free(1), Free(0)
            ])
        ], [VMValue.FromInteger(0), VMValue.FromInteger(300_000), VMValue.FromInteger(1)]);
        var executor = TestExecutor.Create(script);

        Assert.True(executor.ExecuteScript(), executor.LastError?.ToString());
        Assert.Equal(PAGE, executor.UsedMemory);
    }

    [Fact]
    public void Dump_ShowsOnlyTheLength()
        => Assert.Equal("[0]: `array(9)`\n[2]: `1`\n", Run(Create(0, 9), Load(2, 1), Set(2, 0, 0)).DumpMemory());

    [Fact]
    public void Chunk_FillsTheArrayOfItsCaller()
    {
        var executor = Run(
        [
            Args.Chunk("main", [Create(3, 2), I(OpCodes.Arg, Args.Mem(3)), I(OpCodes.Call, Args.Mem(5), Args.Label(1)), Get(4, 3, 1)]),
            Args.Chunk("fill", [Load(1, 7), Set(1, 0, 1)])
        ]);

        Assert.Equal(VMValue.FromInteger(7), executor.GetValueInMemory(4));
        Assert.Equal(PAGE + Bytes(2), executor.UsedMemory);
    }

    [Fact]
    public void Chunk_ReturnsAnArrayThatOnlyItHeld()
    {
        var executor = Run(
        [
            Args.Chunk("main", [I(OpCodes.Call, Args.Mem(0), Args.Label(1)), Get(1, 0, 0), Get(1, 1, 0)]),
            // The first result is dropped for the second one. The inner array is held only by the outer one.
            Args.Chunk("make", [Create(0, 5), I(OpCodes.Res, Args.Mem(0)), Create(0, 1), Create(1, 1), Load(2, 7), Set(2, 1, 0),
                Set(1, 0, 0), I(OpCodes.Res, Args.Mem(0)), Free(0), Free(1)])
        ]);

        Assert.Equal(VMValue.FromInteger(7), executor.GetValueInMemory(1));
        Assert.Equal(PAGE + 2 * Bytes(1), executor.UsedMemory);
    }

    [Fact]
    public void ArgumentThatOnlyTheCallHolds_Survives()
    {
        var executor = Run(
        [
            Args.Chunk("main", [Create(0, 1), Load(1, 7), Set(1, 0, 0), I(OpCodes.Arg, Args.Mem(0)), Free(0),
                I(OpCodes.Call, Args.Mem(2), Args.Label(1))]),
            Args.Chunk("read", [Get(1, 0, 0), I(OpCodes.Res, Args.Mem(1)), I(OpCodes.Arg, Args.Mem(0))])
        ]);

        Assert.Equal(VMValue.FromInteger(7), executor.GetValueInMemory(2));
        Assert.Equal(PAGE, executor.UsedMemory);
    }

    private sealed class ReverseHook : Hook<VMValue[], VMValue[]>
    {
        internal ReverseHook() : base("Test::Reverse")
        {
        }

        protected override VMValue[] Execute(VMValue[] argument, CancellationToken cancellationToken)
        {
            Array.Reverse(argument);
            return argument;
        }
    }

    private sealed class FixedHook(VMValue result) : Hook(HookSignature.Parse("Test::Reverse(array) -> array"))
    {
        protected override VMValue Execute(ReadOnlySpan<VMValue> arguments, CancellationToken cancellationToken)
            => result.IsUndefined ? arguments[0] : result;
    }

    private static Executor CreateWithHook(Hook hook, ExecutorLimits? limits = null)
    {
        var script = Args.Build("arrays", s_constants, Create(0, 2), Load(1, 7), Set(1, 0, 0), I(OpCodes.Arg, Args.Mem(0)),
            I(OpCodes.Exec, Args.Mem(2), new ScriptInstructionArgument(0, InstructionArgumentType.External)));
        script.Hooks = [HookSignature.Parse("Test::Reverse( array )->array")];
        Assert.True(ScriptValidator.Validate(script).IsValid);
        var executor = new Executor(script, limits);
        Assert.Empty(executor.Attach(new HookRegistry().Register(hook)));
        return executor;
    }

    [Fact]
    public void Hook_GetsAndReturnsCopies()
    {
        var executor = CreateWithHook(new ReverseHook());

        Assert.True(executor.ExecuteScript(), executor.LastError?.ToString());
        Assert.Equal("[7, ]", executor.GetValueInMemory(0).ToString());
        Assert.Equal("[, 7]", executor.GetValueInMemory(2).ToString());
        Assert.Equal(PAGE + 2 * Bytes(2), executor.UsedMemory);

        executor = CreateWithHook(new FixedHook(default));
        Assert.True(executor.ExecuteScript());
        Assert.NotEqual(executor.GetValueInMemory(0), executor.GetValueInMemory(2));
    }

    [Fact]
    public void HostArray_IsCopiedForEachRunWithItsSharing()
    {
        var row = VMValue.FromArray(VMValue.FromInteger(1));
        var hook = new FixedHook(VMValue.FromArray(row, VMValue.Undefined, row));

        foreach (var executor in (Executor[])[CreateWithHook(hook), CreateWithHook(hook)])
            for (var run = 0; run < 2; run++)
            {
                Assert.True(executor.ExecuteScript());
                var table = executor.GetValueInMemory(2).AsArray();
                Assert.Equal(table[0], table[2]);
                Assert.NotEqual(row, table[0]);
                Assert.Equal(PAGE + Bytes(2) + Bytes(3) + Bytes(1), executor.UsedMemory);
            }
    }

    [Fact]
    public void HostArray_IsLimited()
    {
        var large = CreateWithHook(new FixedHook(VMValue.FromArray(new VMValue[2_000_000])));
        Assert.False(large.ExecuteScript());
        Assert.Equal(ErrorCodes.VM2024_MemoryLimitExceeded, large.LastError!.Code);

        var integer = CreateWithHook(new FixedHook(VMValue.FromArray(VMValue.FromInteger(BigInteger.One << 100_000))));
        Assert.False(integer.ExecuteScript());
        Assert.Equal(ErrorCodes.VM2017_IntegerTooLarge, integer.LastError!.Code);
    }

    [Fact]
    public void HostArray_HoldsOneKindAndItsOwnElements()
    {
        Assert.Throws<ArgumentException>(() => VMValue.FromArray(VMValue.FromInteger(1), VMValue.FromFloat(1)));
        Assert.Throws<ArgumentException>(() => VMValue.FromArray(VMValue.FromInteger(1), VMValue.Undefined, VMValue.FromString("a")));

        VMValue[] elements = [VMValue.FromInteger(1)];
        var array = VMValue.FromArray(elements);
        elements[0] = VMValue.FromInteger(2);
        array.AsArray()[0] = VMValue.FromInteger(3);
        Assert.Equal("[1]", array.ToString());
        Assert.True(array.IsArray);
        Assert.False(array.IsUndefined);
    }

    [Fact]
    public void Memory_CopiesAnArrayFromAnotherOne()
    {
        var first = new ExecutorMemory();
        var second = new ExecutorMemory();
        first.SetSlot(0, VMValue.FromArray(VMValue.FromInteger(1)));
        second.SetSlot(0, first.GetSlot(0));

        Assert.NotEqual(first.GetSlot(0), second.GetSlot(0));
        first.RemoveSlot(0);
        second.RemoveSlot(0);
        Assert.Equal((PAGE, PAGE), (first.UsedBytes, second.UsedBytes));
    }
}
