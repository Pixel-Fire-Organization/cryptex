using System.Numerics;
using Cryptex.VM.Composition;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Test.InstructionsTests;

/// <summary>Tests <c>arg</c>, <c>call</c>, <c>res</c> and <c>ret</c> together, because none does much alone.</summary>
public sealed class CallTest
{
    private const int PAGE = 1024 * 40;

    // Constant n has the value n, and the last one is a text.
    private static readonly VMValue[] s_constants =
        [.. Enumerable.Range(0, 10).Select(i => VMValue.FromInteger(i)), VMValue.FromString(new string('x', 1_000))];

    private const int TEXT = 10;

    private static ScriptInstruction Load(int slot, int constant) => new(OpCodes.Load, [Args.Mem(slot), Args.Const(constant)]);
    private static ScriptInstruction Copy(int to, int from) => new(OpCodes.Load, [Args.Mem(to), Args.Mem(from)]);
    private static ScriptInstruction Arg(int slot) => new(OpCodes.Arg, [Args.Mem(slot)]);
    private static ScriptInstruction Call(int slot, int chunk) => new(OpCodes.Call, [Args.Mem(slot), Args.Label(chunk)]);
    private static ScriptInstruction Res(int slot) => new(OpCodes.Res, [Args.Mem(slot)]);
    private static ScriptInstruction Exit(int constant) => new(OpCodes.Exit, [Args.Const(constant)]);

    // The first chunk is the entry point.
    private static Executor Create(ExecutorLimits? limits, params ScriptInstruction[][] chunks)
    {
        var script = new Script("calls", Executor.VM_VERSION, 0, [.. chunks.Select((c, i) => Args.Chunk($"chunk{i}", c))], s_constants);
        var result = ScriptValidator.Validate(script, limits);
        Assert.True(result.IsValid, string.Join(" ", result.Errors.Select(e => e.Message)));
        return new Executor(script, limits);
    }

    private static Executor Run(params ScriptInstruction[][] chunks)
    {
        var executor = Create(null, chunks);
        Assert.True(executor.ExecuteScript(), executor.LastError?.ToString());
        return executor;
    }

    private static void AssertFails(Executor executor, ErrorCodes code, int chunk, int instruction)
    {
        Assert.False(executor.ExecuteScript());
        var error = executor.LastError!;
        Assert.Equal((code, chunk, $"chunk{chunk}", instruction),
            (error.Code, error.ChunkIndex, error.ChunkName, error.InstructionIndex));
    }

    // $0 calls until it is 0. Each level keeps its own number until the inner call is done.
    private static ScriptInstruction[] Factorial(int self) =>
    [
        Load(1, 1),
        new ScriptInstruction(OpCodes.Cmp, [Args.Mem(0), Args.Mem(1)]),
        new ScriptInstruction(OpCodes.Jgr, [Args.Label(5)]),
        Res(1),
        Args.Ret,
        Copy(2, 0),
        new ScriptInstruction(OpCodes.Dec, [Args.Mem(2)]),
        Arg(2),
        Call(3, self),
        new ScriptInstruction(OpCodes.Mul, [Args.Mem(0), Args.Mem(3)]),
        Res(0)
    ];

    // Calls itself as often as $0 says, and returns.
    private static ScriptInstruction[] Descend(int self) =>
    [
        Load(1, 0),
        new ScriptInstruction(OpCodes.Cmp, [Args.Mem(0), Args.Mem(1)]),
        new ScriptInstruction(OpCodes.Jgr, [Args.Label(4)]),
        Args.Ret,
        new ScriptInstruction(OpCodes.Dec, [Args.Mem(0)]),
        Arg(0),
        Call(2, self)
    ];

    [Fact]
    public void RecursiveCalls_KeepTheirOwnSlots()
    {
        var executor = Run([Load(0, 9), Copy(1, 0), new ScriptInstruction(OpCodes.Mul, [Args.Mem(1), Args.Mem(0)]), Arg(1), Call(2, 1)],
            Factorial(1));

        var expected = Enumerable.Range(1, 81).Aggregate(BigInteger.One, (product, i) => product * i);
        Assert.Equal(VMValue.FromInteger(expected), executor.GetValueInMemory(2));
        Assert.Equal(VMValue.FromInteger(9), executor.GetValueInMemory(0));
        Assert.Equal(VMValue.FromInteger(81), executor.GetValueInMemory(1));
    }

    [Fact]
    public void Arguments_ArriveInOrderInTheFirstSlots()
    {
        // The chunk ends the script, so that its slots stay visible.
        var executor = Run([Load(5, 7), Load(6, 8), Arg(6), Arg(9), Arg(5), Call(0, 1)], [Copy(3, 0), Exit(0)]);

        Assert.Equal("[0]: `8`\n[2]: `7`\n[3]: `8`\n", executor.DumpMemory());
    }

    [Fact]
    public void Argument_IsACopy()
    {
        var executor = Run([Load(0, 5), Arg(0), Load(0, 6), Call(1, 1)], [new ScriptInstruction(OpCodes.Inc, [Args.Mem(0)]), Res(0)]);

        Assert.Equal("[0]: `6`\n[1]: `6`\n", executor.DumpMemory());
    }

    [Fact]
    public void Arguments_BelongToOneCallOnly()
    {
        // Chunk 1 collects one that it does not use. Neither the next call nor the caller may get it.
        var executor = Run([Load(0, 5), Arg(0), Call(1, 1), Call(2, 2)], [Arg(0)], [Res(0)]);

        Assert.Equal("[0]: `5`\n", executor.DumpMemory());
    }

    [Fact]
    public void Result_IsEmptyWithoutRes_AndTheLastOneWins()
    {
        var executor = Run([Load(0, 5), Load(1, 5), Call(0, 1), Call(1, 2)],
            [],
            [Load(0, 7), Res(0), Load(0, 8), Res(0), Load(0, 9)]);

        Assert.Equal("[1]: `8`\n", executor.DumpMemory());
    }

    [Fact]
    public void Result_SurvivesACallAfterRes()
    {
        var executor = Run([Call(0, 1)], [Load(0, 3), Res(0), Call(1, 2)], [Load(0, 4), Res(0)]);

        Assert.Equal("[0]: `3`\n", executor.DumpMemory());
    }

    [Fact]
    public void SlotsOfOtherChunks_AreNotVisible()
    {
        // Chunk 1 is called twice. The second time it must not find what it stored the first time.
        var executor = Run([Load(0, 5), Load(2000, 5), Call(1, 1), Call(2, 1)],
            [Copy(3, 1), Copy(4, 2000), Load(1, 6), Load(2000, 6), Res(3)]);

        Assert.Equal("[0]: `5`\n[2000]: `5`\n", executor.DumpMemory());
    }

    [Fact]
    public void EveryChunk_MayUseTheHighestSlot()
    {
        const int HIGHEST = ExecutorLimits.DEFAULT_HIGHEST_SLOT;
        var executor = Run([Load(HIGHEST, 5), Call(0, 1)], [Load(HIGHEST, 6), Res(HIGHEST)]);

        Assert.Equal(VMValue.FromInteger(6), executor.GetValueInMemory(0));
        Assert.Equal(VMValue.FromInteger(5), executor.GetValueInMemory(HIGHEST));
    }

    [Fact]
    public void RetInTheFirstChunk_EndsTheScript()
    {
        var executor = Run([Load(0, 5), Args.Ret, Load(0, 6), Args.Ret]);

        Assert.Equal(VMValue.FromInteger(5), executor.GetValueInMemory(0));
        Assert.Equal(0, executor.GetExitCode());
    }

    [Fact]
    public void ExitInACall_EndsTheScript()
    {
        var executor = Run([Call(0, 1), Exit(1)], [Call(0, 2), Exit(2)], [Exit(3)]);

        Assert.Equal(3, executor.GetExitCode());
        // The next run starts at the beginning again.
        Assert.True(executor.ExecuteChunk(1));
        Assert.Equal(3, executor.GetExitCode());
    }

    [Fact]
    public void ErrorInACall_NamesTheCalledChunk()
        => AssertFails(Create(null, [Call(0, 1)], [Load(0, 0), new ScriptInstruction(OpCodes.Inc, [Args.Mem(1)])]),
            ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation, 1, 1);

    [Fact]
    public void ErrorAfterACall_NamesTheCaller()
        => AssertFails(Create(null, [Call(0, 1), new ScriptInstruction(OpCodes.Inc, [Args.Mem(0)])], []),
            ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation, 0, 1);

    [Fact]
    public void ErrorFlagOfACall_ReachesTheCaller()
    {
        var executor = Run([Call(0, 1), new ScriptInstruction(OpCodes.GetError, [Args.Mem(1)])],
            [new ScriptInstruction(OpCodes.Read, [Args.Mem(0)])]);

        Assert.Equal(VMValue.FromInteger((int)ErrorCodes.VM2037_NoInputAvailable), executor.GetValueInMemory(1));
    }

    [Fact]
    public void ResInTheFirstChunk_IsAnError()
        => AssertFails(Create(null, [Load(0, 0), Res(0)]), ErrorCodes.VM2029_ReturnWithoutCall, 0, 1);

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void CallDepth_IsLimited(int limit, bool succeeds)
    {
        // One call from the first chunk, and four from the chunk to itself.
        var executor = Create(new ExecutorLimits { MaxCallDepth = limit }, [Load(0, 4), Arg(0), Call(0, 1)], Descend(1));

        if (succeeds)
            Assert.True(executor.ExecuteScript());
        else
            AssertFails(executor, ErrorCodes.VM2027_CallDepthExceeded, 1, 6);
    }

    [Fact]
    public void EndlessRecursion_StopsTheScript()
    {
        AssertFails(Create(null, [Call(0, 0)]), ErrorCodes.VM2027_CallDepthExceeded, 0, 0);
        AssertFails(Create(new ExecutorLimits { MaxCallDepth = int.MaxValue, MaxMemory = 10_000_000 }, [Call(0, 0)]),
            ErrorCodes.VM2024_MemoryLimitExceeded, 0, 0);
    }

    [Fact]
    public void NumberOfArguments_IsLimited()
    {
        ScriptInstruction[] Pass(int count) => [Load(0, 5), .. Enumerable.Repeat(Arg(0), count), Call(1, 1)];

        Assert.Equal(VMValue.FromInteger(5), Run(Pass(255), [Res(254)]).GetValueInMemory(1));
        AssertFails(Create(null, Pass(256), []), ErrorCodes.VM2028_TooManyCallArguments, 0, 256);
        AssertFails(Create(new ExecutorLimits { MaxCallArguments = 1 }, Pass(2), []), ErrorCodes.VM2028_TooManyCallArguments, 0, 2);
    }

    [Fact]
    public void Calls_GiveTheirMemoryBack()
    {
        // The call gets a text, stores copies, collects an argument that it does not use, and returns the text.
        ScriptInstruction[] callee = [Copy(1, 0), Copy(1500, 0), Res(0), Res(1), Arg(0)];
        ScriptInstruction[] call = [Load(0, TEXT), Arg(0), Call(1, 1)];

        var once = Run(call, callee);
        var often = Run([.. Enumerable.Repeat(call, 50).SelectMany(c => c)], callee);

        Assert.Equal(2 * PAGE + 2 * (24 + 2_000), once.UsedMemory);
        Assert.Equal(once.UsedMemory, often.UsedMemory);
    }

    [Fact]
    public void ArgumentsAndResults_CountAgainstTheMemoryLimit()
    {
        var limits = new ExecutorLimits { MaxMemory = PAGE + 3 * 2_024 };

        AssertFails(Create(limits, [Load(0, TEXT), Arg(0), Arg(0), Arg(0)]), ErrorCodes.VM2024_MemoryLimitExceeded, 0, 2);
        AssertFails(Create(limits, [Call(0, 1)], [Load(0, TEXT), Load(1, TEXT), Res(0)]),
            ErrorCodes.VM2024_MemoryLimitExceeded, 1, 2);
    }

    [Fact]
    public void CallsInALoop_AllocateNoObjects()
    {
        Allocated(10); // Whatever is created once.
        var more = Allocated(9 * 9 * 9 * 9) - Allocated(10);

        // One object per call would be at least 157,000 bytes.
        Assert.InRange(more, -10_000, 10_000);

        static long Allocated(int rounds)
        {
            var script = new Script("loop", [
                Args.Chunk("main", [
                    Load(0, 0), Load(1, 1), Arg(0), Call(2, 1), new ScriptInstruction(OpCodes.Inc, [Args.Mem(0)]),
                    new ScriptInstruction(OpCodes.Cmp, [Args.Mem(0), Args.Mem(1)]),
                    new ScriptInstruction(OpCodes.Jls, [Args.Label(2)])
                ]),
                Args.Chunk("callee", [Res(0)])
            ], [VMValue.FromInteger(0), VMValue.FromInteger(rounds)]);
            var executor = TestExecutor.Create(script);

            var before = GC.GetAllocatedBytesForCurrentThread();
            Assert.True(executor.ExecuteScript());
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
    }

    [Fact]
    public void ChangedScripts_CannotLeaveAChunk()
    {
        // The executor does not notice changes inside a chunk, so it has to check these itself.
        var open = TestExecutor.Create(new Script("open", [new ScriptChunk("main", [Load(0, 0)])], s_constants));
        Assert.False(open.ExecuteScript());
        Assert.Equal(ErrorCodes.VM2038_MissingReturn, open.LastError!.Code);

        var lost = TestExecutor.Create(new Script("lost", [Args.Chunk("main", [Call(0, 1)])], s_constants));
        Assert.False(lost.ExecuteScript());
        Assert.Equal(ErrorCodes.VM2000_NoChunkFoundToExecute, lost.LastError!.Code);
    }

    private static ScriptComposer Composed() => ScriptComposer.Create("composed")
        .AddChunk("main", c => c.EmitCall(0, "second").Emit(OpCodes.Ret))
        .AddChunk("first", c => c.Emit(OpCodes.Ret))
        .AddChunk("second", c => c.EmitCall(0, "main").EmitCall(0, "first").Emit(OpCodes.Ret));

    private static int[] Targets(Script script, int chunk)
        => [.. script.Chunks[chunk].Instructions.Where(i => i.Code == OpCodes.Call).Select(i => i.Args[1].Value)];

    [Fact]
    public void Composer_FindsChunksByName()
    {
        var script = Composed().Build();

        Assert.Equal([2], Targets(script, 0));
        Assert.Equal([0, 1], Targets(script, 2));
        Assert.True(ScriptValidator.Validate(script).IsValid);
    }

    [Fact]
    public void Composer_LeavesUnknownNamesToTheValidator()
    {
        var script = Composed().RemoveChunk("first").Build();

        Assert.Equal([1], Targets(script, 0));
        Assert.Equal([0, -1], Targets(script, 1));
        var error = Assert.Single(ScriptValidator.Validate(script).Errors);
        Assert.Equal((ScriptValidationErrorCode.InvalidCallTarget, "second", 1), (error.Code, error.ChunkName, error.InstructionIndex));
    }

    [Fact]
    public void Composer_RenumbersCallsOfAnExistingScript()
    {
        var original = Composed().Build();
        var changed = ScriptComposer.FromExisting(original)
            .ReplaceChunk("main", c => c.InsertAt(0, Call(1, 1)).InsertAt(2, Call(1, 2)))
            .RemoveChunk("first")
            .Build();

        // Of the chunks 1, 2 and 2, chunk 1 is gone and chunk 2 has moved.
        Assert.Equal([-1, 1, 1], Targets(changed, 0));
        Assert.Equal([0, -1], Targets(changed, 1));
        Assert.Equal([0, 1], Targets(original, 2));
        Assert.True(ScriptValidator.Validate(original).IsValid);
    }
}
