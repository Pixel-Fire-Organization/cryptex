using System.Numerics;
using Cryptex.Test.LoadersTest;
using Cryptex.VM.Composition;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Execution.Scripts.Validation;
using Cryptex.VM.Hooks;

namespace Cryptex.Test;

public sealed class HookTest
{
    private sealed class Player
    {
        public long Health { get; set; } = 50;
    }

    private sealed class HealHook(Player player) : Hook<long, long>("Player::Heal")
    {
        protected override long Execute(long amount, CancellationToken cancellationToken)
            => player.Health += Math.Clamp(amount, 0, 30);
    }

    // For everything that needs no class of its own.
    private sealed class TestHook(string signature, Func<VMValue[], CancellationToken, VMValue> execute)
        : Hook(HookSignature.Parse(signature))
    {
        protected override VMValue Execute(ReadOnlySpan<VMValue> arguments, CancellationToken cancellationToken)
            => execute(arguments.ToArray(), cancellationToken);
    }

    private sealed class JoinHook() : Hook<int, BigInteger, decimal, string, string>("Test::Join")
    {
        protected override string Execute(int a, BigInteger b, decimal c, string d, CancellationToken cancellationToken)
            => FormattableString.Invariant($"{a}|{b}|{c}|{d}");
    }

    private sealed class LogHook(List<string> lines) : Hook<string, NoResult>("Log::Write")
    {
        protected override NoResult Execute(string line, CancellationToken cancellationToken)
        {
            lines.Add(line);
            return default;
        }
    }

    private sealed class NullHook() : Hook<string>("Test::Null")
    {
        protected override string Execute(CancellationToken cancellationToken) => null!;
    }

    private sealed class Typed<T, TResult>() : Hook<T, TResult>("Test::Typed")
    {
        protected override TResult Execute(T argument, CancellationToken cancellationToken) => default!;
    }

    // Loads the arguments into slots from 1, calls the hook, and leaves the result in slot 0.
    private static Script Calling(string signature, params VMValue[] arguments)
    {
        var composer = ScriptComposer.Create("hooks");
        var hook = composer.DeclareHook(signature);
        return composer.AddChunk("main", c =>
        {
            for (var i = 0; i < arguments.Length; i++)
            {
                c.Emit(OpCodes.Load, Args.Mem(i + 1), Args.Const(composer.AddConstant(arguments[i])));
                c.Emit(OpCodes.Arg, Args.Mem(i + 1));
            }

            c.EmitExec(0, hook).Emit(OpCodes.Ret);
        }).Build();
    }

    private static Executor Attached(Script script, params Hook[] hooks)
    {
        Assert.True(ScriptValidator.Validate(script).IsValid);
        var registry = new HookRegistry();
        foreach (var hook in hooks)
            registry.Register(hook);

        var executor = new Executor(script);
        Assert.Empty(executor.Attach(registry));
        return executor;
    }

    private static ScriptRuntimeError Fails(Executor executor, ErrorCodes code)
    {
        Assert.False(executor.ExecuteScript());
        Assert.Equal(code, executor.LastError!.Code);
        return executor.LastError;
    }

    [Fact]
    public void Hook_GetsTheArgumentAndGivesAResult()
    {
        var player = new Player();
        var executor = Attached(Calling("Player::Heal(int) -> int", VMValue.FromInteger(25)), new HealHook(player));

        Assert.True(executor.ExecuteScript());
        Assert.Equal(75, player.Health);
        Assert.Equal(VMValue.FromInteger(75), executor.GetValueInMemory(0));
    }

    [Fact]
    public void Hook_WorksInTheLoadedFile()
    {
        var data = ScriptLoader.Save(Calling("Player::Heal(int) -> int", VMValue.FromInteger(1)));
        var script = ScriptLoader.Load(data, FileBytes.AllowDebug)!;

        Assert.Equal("Player::Heal(int) -> int", Assert.Single(script.Hooks).ToString());
        Assert.True(Attached(script, new HealHook(new Player())).ExecuteScript());
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"Heal\"")]
    [InlineData("\"Player::Heal(object)\"")]
    public void DamagedDeclaration_MakesTheFileUnreadable(string hook)
    {
        var data = FileBytes.FromJson($$$"""
            {"Script":{"EntryPoint":0,"Hooks":[{{{hook}}}],"Chunks":[{"Instructions":[{"Code":26,"Args":[]}]}]},"Constants":[]}
            """);

        Assert.Null(ScriptLoader.LoadAndValidate(data, out var result, FileBytes.AllowDebug));
        Assert.Equal(ScriptValidationErrorCode.CouldNotLoad, Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void EveryType_IsConverted()
    {
        var large = BigInteger.One << 100;
        var executor = Attached(Calling("Test::Join(int, int, float, string) -> string", VMValue.FromInteger(-1),
            VMValue.FromInteger(large), VMValue.FromFloat(1.50m), VMValue.FromString("é")), new JoinHook());

        Assert.True(executor.ExecuteScript());
        Assert.Equal(VMValue.FromString($"-1|{large}|1.50|é"), executor.GetValueInMemory(0));
    }

    [Fact]
    public void HookWithoutResult_EmptiesTheSlot()
    {
        List<string> lines = [];
        var script = Calling("Log::Write(string)", VMValue.FromString("a"));
        script.Chunks[0].Instructions = [new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]), .. script.Chunks[0].Instructions];
        var executor = Attached(script, new LogHook(lines));

        Assert.True(executor.ExecuteScript());
        Assert.Equal(["a"], lines);
        Assert.Equal(VMValue.Undefined, executor.GetValueInMemory(0));
    }

    [Fact]
    public void NumbersThatDoNotFit_AreRefusedBeforeTheCall()
    {
        var player = new Player();
        foreach (var amount in (BigInteger[])[(BigInteger)long.MaxValue + 1, (BigInteger)long.MinValue - 1])
            Fails(Attached(Calling("Player::Heal(int) -> int", VMValue.FromInteger(amount)), new HealHook(player)),
                ErrorCodes.VM2012_InstructionArgumentIsOutOfRange);
        Assert.Equal(50, player.Health);

        foreach (var (value, fits) in ((BigInteger, bool)[])[(int.MaxValue, true), (int.MinValue, true),
                     (int.MaxValue + 1L, false), (int.MinValue - 1L, false), (BigInteger.One << 70, false)])
            Assert.Equal(fits, Attached(Calling("Test::Typed(int)", VMValue.FromInteger(value)), new Typed<int, NoResult>()).ExecuteScript());
    }

    [Fact]
    public void Attach_ListsEveryProblemAndAttachesNothing()
    {
        var composer = ScriptComposer.Create("hooks");
        composer.DeclareHook("Player::Heal(int) -> int");
        composer.DeclareHook("Player::Kill()");
        composer.DeclareHook("Log::Write(int)");
        var script = composer.AddChunk("main", c => c.Emit(OpCodes.Ret)).Build();
        Assert.True(ScriptValidator.Validate(script).IsValid);
        var registry = new HookRegistry().Register(new HealHook(new Player())).Register(new LogHook([]));
        var executor = new Executor(script);

        Fails(executor, ErrorCodes.VM2039_HooksNotAttached);
        var problems = executor.Attach(registry);

        Assert.Equal(
        [
            "The hook Player::Kill() does not exist.",
            "The script needs the hook Log::Write(int), but the application has Log::Write(string)."
        ], problems.Select(p => p.ToString()));
        Assert.Equal((-1, -1), (Fails(executor, ErrorCodes.VM2039_HooksNotAttached).ChunkIndex, executor.LastError!.InstructionIndex));
    }

    [Fact]
    public void ChangedDeclarations_HaveToBeAttachedAgain()
    {
        var script = Calling("Player::Heal(int) -> int", VMValue.FromInteger(1));
        var executor = Attached(script, new HealHook(new Player()));

        script.Hooks = [HookSignature.Parse("Player::Kill(int) -> int")];
        Fails(executor, ErrorCodes.VM2022_ScriptNotValidated);
        Assert.True(ScriptValidator.Validate(script).IsValid);
        Fails(executor, ErrorCodes.VM2039_HooksNotAttached);
    }

    [Fact]
    public void TwoRegistries_OfferDifferentHooks()
    {
        var script = Calling("Test::Id() -> int");
        var first = Attached(script, new TestHook("Test::Id() -> int", (_, _) => VMValue.FromInteger(1)));
        var second = Attached(script, new TestHook("Test::Id() -> int", (_, _) => VMValue.FromInteger(2)));

        Assert.True(first.ExecuteScript());
        Assert.True(second.ExecuteScript());
        Assert.Equal(VMValue.FromInteger(1), first.GetValueInMemory(0));
        Assert.Equal(VMValue.FromInteger(2), second.GetValueInMemory(0));
        Assert.NotEmpty(new Executor(script).Attach(new HookRegistry()));
    }

    [Fact]
    public void SameName_CannotBeRegisteredTwice()
    {
        var registry = new HookRegistry().Register(new LogHook([]));

        Assert.Throws<ArgumentException>(() => registry.Register(new TestHook("Log::Write()", (_, _) => default)));
    }

    [Fact]
    public void WrongArguments_StopTheScript()
    {
        var called = false;
        var hook = new TestHook("Test::Two(int, string)", (_, _) =>
        {
            called = true;
            return default;
        });
        var one = VMValue.FromInteger(1);
        var text = VMValue.FromString("a");

        foreach (var arguments in (VMValue[][])[[], [one], [one, one], [text, one], [one, text, text], [one, VMValue.Undefined]])
            Fails(Attached(Calling("Test::Two(int, string)", arguments), hook), ErrorCodes.VM2034_HookSignatureMismatch);

        Assert.False(called);
        Assert.True(Attached(Calling("Test::Two(int, string)", one, text), hook).ExecuteScript());
    }

    [Fact]
    public void WrongResult_StopsTheScript()
    {
        foreach (var result in (VMValue[])[VMValue.Undefined, VMValue.FromString("1"), VMValue.FromFloat(1)])
            Fails(Attached(Calling("Test::Id() -> int"), new TestHook("Test::Id() -> int", (_, _) => result)),
                ErrorCodes.VM2034_HookSignatureMismatch);

        Fails(Attached(Calling("Test::Id()"), new TestHook("Test::Id()", (_, _) => VMValue.FromInteger(1))),
            ErrorCodes.VM2034_HookSignatureMismatch);
        Fails(Attached(Calling("Test::Null() -> string"), new NullHook()), ErrorCodes.VM2035_HookFailed);
    }

    [Fact]
    public void ExceptionInAHook_BecomesAScriptError()
    {
        var error = Fails(Attached(Calling("Test::Id()"), new TestHook("Test::Id()", (_, _) => throw new IOException("message"))),
            ErrorCodes.VM2035_HookFailed);

        Assert.Equal("message", Assert.IsType<IOException>(error.Cause).Message);
        Assert.Equal(("main", 0), (error.ChunkName, error.InstructionIndex));
        Assert.DoesNotContain("message", error.Message);
    }

    [Fact]
    public void Hook_CannotRunItsOwnExecutorAgain()
    {
        Executor? executor = null;
        var script = Calling("Test::Id()");
        var other = TestExecutor.Create(Args.Build("other", []));
        var hook = new TestHook("Test::Id()", (_, _) =>
        {
            Assert.True(other.ExecuteScript());
            executor!.ExecuteScript();
            return default;
        });
        executor = Attached(script, hook);

        Assert.IsType<InvalidOperationException>(Fails(executor, ErrorCodes.VM2035_HookFailed).Cause);
        // The refused run changed nothing, and the executor can be used again.
        Assert.Empty(executor.Attach(new HookRegistry().Register(new TestHook("Test::Id()", (_, _) => default))));
        Assert.True(executor.ExecuteScript());
    }

    [Fact]
    public void Hook_CanBeCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        var executor = Attached(Calling("Test::Id()"), new TestHook("Test::Id()", (_, token) =>
        {
            cancellation.Cancel();
            token.ThrowIfCancellationRequested();
            return default;
        }));

        Assert.False(executor.ExecuteScript(cancellation.Token));
        Assert.Equal(ErrorCodes.VM2026_ExecutionCancelled, executor.LastError!.Code);
    }

    [Fact]
    public void ResultsAndArguments_AreCharged()
    {
        var script = Calling("Test::Text(string) -> string", VMValue.FromString(new string('a', 100)));
        Executor Create(int length) => Attached(script,
            new TestHook("Test::Text(string) -> string", (_, _) => VMValue.FromString(new string('b', length))));

        var executor = Create(10);
        Assert.True(executor.ExecuteScript());
        // The page and both texts. The argument itself does not count any more.
        Assert.Equal(1024 * 40 + (24 + 200) + (24 + 20), executor.UsedMemory);
        Fails(Create(40_000_000), ErrorCodes.VM2024_MemoryLimitExceeded);
        Fails(Attached(Calling("Test::Id() -> int"), new TestHook("Test::Id() -> int",
            (_, _) => VMValue.FromInteger(BigInteger.One << 100_000))), ErrorCodes.VM2017_IntegerTooLarge);
    }

    [Fact]
    public void Validator_ChecksDeclarations()
    {
        var exec = new ScriptInstruction(OpCodes.Exec, [Args.Mem(0), new ScriptInstructionArgument(1, InstructionArgumentType.External)]);
        var script = Args.Build("hooks", [], exec);

        script.Hooks = [HookSignature.Parse("A::B()")];
        Assert.Equal(ScriptValidationErrorCode.UndeclaredHook, Assert.Single(ScriptValidator.Validate(script).Errors).Code);
        script.Hooks = [HookSignature.Parse("A::B()"), HookSignature.Parse("A::C()")];
        Assert.True(ScriptValidator.Validate(script).IsValid);
        script.Hooks = [HookSignature.Parse("A::B()"), HookSignature.Parse("A::B(int)")];
        Assert.Equal(ScriptValidationErrorCode.DuplicateHook, Assert.Single(ScriptValidator.Validate(script).Errors).Code);
        script.Hooks = [HookSignature.Parse("A::B()"), null!];
        Assert.Equal(ScriptValidationErrorCode.MissingData, Assert.Single(ScriptValidator.Validate(script).Errors).Code);
    }

    [Fact]
    public void Composer_DeclaresAHookOnce()
    {
        var composer = ScriptComposer.Create("hooks");
        Assert.Equal(0, composer.DeclareHook("A::B(int)"));
        Assert.Equal(1, composer.DeclareHook("A::C()"));
        Assert.Equal(0, composer.DeclareHook("A::B( int )"));
        Assert.Throws<FormatException>(() => composer.DeclareHook("A"));

        var script = ScriptComposer.FromExisting(composer.Build()).Build();
        Assert.Equal(["A::B(int)", "A::C()"], script.Hooks.Select(h => h.ToString()));
    }

    [Fact]
    public void OtherTypes_AreRefused()
    {
        Assert.Throws<NotSupportedException>(() => new Typed<double, NoResult>());
        Assert.Throws<NotSupportedException>(() => new Typed<int, bool>());
        Assert.Throws<NotSupportedException>(() => new Typed<NoResult, int>());
        Assert.Equal("Test::Typed(float) -> int", new Typed<decimal, BigInteger>().Signature.ToString());
    }
}
