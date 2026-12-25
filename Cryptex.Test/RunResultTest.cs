using Cryptex.Exceptions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Test;

[Collection(ErrorOutput.NAME)]
public sealed class RunResultTest
{
    private static readonly VMValue[] s_constants = [VMValue.FromInteger(5), VMValue.FromInteger(0), VMValue.FromInteger(2015)];

    private static ScriptInstruction Load(int slot, int constant) => new(OpCodes.Load, [Args.Mem(slot), Args.Const(constant)]);

    private static Executor Validated(params ScriptChunk[] chunks)
    {
        var script = new Script("result", chunks, s_constants);
        Assert.True(ScriptValidator.Validate(script).IsValid);
        return new Executor(script);
    }

    private static ScriptChunk Main(params ScriptInstruction[] instructions) => new("main", instructions);

    [Fact]
    public void RuntimeError_TellsCodeAndPosition()
    {
        var executor = Validated(
            new ScriptChunk("other", []),
            new ScriptChunk("main", [Load(0, 0), Load(1, 1), new ScriptInstruction(OpCodes.Div, [Args.Mem(0), Args.Mem(1)])])
            {
                DebugData = new ChunkDebugData
                {
                    Positions = [new SourcePosition(0, 1, 1), new SourcePosition(1, 2, 3), new SourcePosition(3, 9, 9)]
                }
            });

        var text = ErrorOutput.Capture(() => Assert.False(executor.ExecuteScript()));

        var error = executor.LastError!;
        Assert.Equal(ErrorCodes.VM2015_DivisionByZero, error.Code);
        Assert.Equal((1, "main", 2), (error.ChunkIndex, error.ChunkName, error.InstructionIndex));
        Assert.Equal(new SourcePosition(1, 2, 3), error.Source);
        Assert.Null(error.Cause);
        Assert.Contains(
            "2015 | Division by zero attempted. In chunk 'main' at instruction 2. Source: line 2, column 3.", text);
    }

    [Fact]
    public void Crash_TellsItsCodeAndPosition()
    {
        var executor = Validated(Main(Load(0, 0), new ScriptInstruction(OpCodes.Crash, [Args.Const(2)])));

        Assert.False(executor.ExecuteScript());
        Assert.Equal(ErrorCodes.VM2015_DivisionByZero, executor.LastError!.Code);
        Assert.Equal(1, executor.LastError.InstructionIndex);
        Assert.Null(executor.LastError.Source);
    }

    [Fact]
    public void EveryRun_StartsFromTheBeginning()
    {
        var executor = Validated(
            Main(Load(0, 0), new ScriptInstruction(OpCodes.Exit, [Args.Const(0)])),
            new ScriptChunk("fail", [new ScriptInstruction(OpCodes.Crash, [Args.Const(2)])]),
            new ScriptChunk("ok", [Load(1, 0)]));

        for (var i = 0; i < 2; i++)
        {
            Assert.True(executor.ExecuteScript());
            Assert.Equal(5, executor.GetExitCode());
            Assert.Equal(VMValue.FromInteger(5), executor.GetValueInMemory(0));

            Assert.False(executor.ExecuteChunk("fail"));
            Assert.Equal(-1, executor.GetExitCode());
            Assert.Equal("<EMPTY>", executor.DumpMemory());

            Assert.True(executor.ExecuteChunk("ok"));
            Assert.Null(executor.LastError);
            Assert.Equal(0, executor.GetExitCode());
            Assert.Equal("[1]: `5`\n", executor.DumpMemory());
        }
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("")]
    public void MissingChunk_IsAnError(string name)
    {
        var executor = Validated(Main());

        Assert.False(executor.ExecuteChunk(name));
        Assert.Equal(ErrorCodes.VM2000_NoChunkFoundToExecute, executor.LastError!.Code);
        Assert.Equal((-1, -1), (executor.LastError.ChunkIndex, executor.LastError.InstructionIndex));
    }

    [Fact]
    public void ScriptThatDidNotPassValidation_IsRefused()
    {
        var script = new Script("result", [Main(Load(0, 0))], s_constants);
        var executor = new Executor(script);
        AssertRefused();

        Assert.True(ScriptValidator.Validate(script).IsValid);
        Assert.True(executor.ExecuteScript());

        script.Chunks = [Main(Load(0, 9))];
        AssertRefused();
        Assert.False(ScriptValidator.Validate(script).IsValid);
        AssertRefused();

        void AssertRefused()
        {
            Assert.False(executor.ExecuteScript());
            Assert.Equal(ErrorCodes.VM2022_ScriptNotValidated, executor.LastError!.Code);
            Assert.Equal("<EMPTY>", executor.DumpMemory());
        }
    }

    [Fact]
    public void ErrorThatTheScriptIgnored_IsVisible()
    {
        var executor = Validated(Main(new ScriptInstruction(OpCodes.Read, [Args.Mem(0)])));
        var original = Console.In;
        Console.SetIn(new StringReader("no number"));
        try
        {
            Assert.True(executor.ExecuteScript());
        }
        finally
        {
            Console.SetIn(original);
        }

        Assert.Equal(ErrorCodes.VM2014_InvalidInputProvided, executor.PendingError);
        Assert.Null(executor.LastError);
    }

    [Fact]
    public void ExceptionsFromTheHostsHandlers_DoNotEscape()
    {
        var executor = Validated(Main(Load(0, 0), new ScriptInstruction(OpCodes.Print, [Args.Mem(0)])));
        var (message, error) = (PrintingDelegates.WriteMessage, PrintingDelegates.WriteError);
        PrintingDelegates.WriteMessage = _ => throw new IOException("message");
        PrintingDelegates.WriteError = _ => throw new IOException("error");
        try
        {
            Assert.False(executor.ExecuteScript());
        }
        finally
        {
            (PrintingDelegates.WriteMessage, PrintingDelegates.WriteError) = (message, error);
        }

        Assert.Equal(ErrorCodes.VM2018_UnexpectedInternalError, executor.LastError!.Code);
        Assert.Equal("message", Assert.IsType<IOException>(executor.LastError.Cause).Message);
    }

    [Fact]
    public void PublicMethods_ThrowAPublicException()
    {
        var error = Assert.Throws<VMRuntimeException>(() => VMValue.FromString("a").AsInteger());

        Assert.True(typeof(VMRuntimeException).IsPublic);
        Assert.Equal(ErrorCodes.VM2011_InvalidDataTypeAtSpecifiedLocation, error.Code);
    }
}
