using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Test.InstructionsTests;

public sealed class ReadInstructionTest
{
    private static Executor Run(string? input, params OpCodes[] codes)
    {
        var instructions = codes.Select((code, i) => new ScriptInstruction(code, [Args.Mem(i)])).ToArray();
        var executor = TestExecutor.Create(Args.Build("read", [], instructions),
            console: input is null ? null : TestExecutor.Input(input));
        Assert.True(executor.ExecuteScript());
        return executor;
    }

    [Theory]
    [InlineData("7", 55)]
    [InlineData("42", '4')]
    [InlineData("\n", '\n')]
    [InlineData(" x", ' ')]
    [InlineData("é", 'é')]
    public void Read_StoresTheCodeOfOneCharacter(string input, int code)
    {
        var executor = Run(input, OpCodes.Read);

        Assert.Equal(VMValue.FromInteger(code), executor.GetValueInMemory(0));
        Assert.Null(executor.PendingError);
    }

    [Fact]
    public void ReadAndReadLine_ContinueWhereTheLastOneStopped()
    {
        var executor = Run("ab\r\nc", OpCodes.Read, OpCodes.ReadLine, OpCodes.Read, OpCodes.Read, OpCodes.GetError);

        Assert.Equal(VMValue.FromInteger('a'), executor.GetValueInMemory(0));
        Assert.Equal(VMValue.FromString("b"), executor.GetValueInMemory(1));
        Assert.Equal(VMValue.FromInteger('c'), executor.GetValueInMemory(2));
        Assert.Equal(VMValue.Undefined, executor.GetValueInMemory(3));
        Assert.Equal(VMValue.FromInteger(2037), executor.GetValueInMemory(4));
    }

    [Theory]
    [InlineData(OpCodes.Read, null)]
    [InlineData(OpCodes.Read, "")]
    [InlineData(OpCodes.ReadLine, null)]
    [InlineData(OpCodes.ReadLine, "")]
    public void WithoutInput_TheScriptCanReact(OpCodes code, string? input)
    {
        var executor = Run(input, code);

        Assert.Equal("<EMPTY>", executor.DumpMemory());
        Assert.Equal(ErrorCodes.VM2037_NoInputAvailable, executor.PendingError);
    }

    [Fact]
    public void ReadLine_TellsAnEmptyLineFromTheEnd()
    {
        var executor = Run("\n", OpCodes.ReadLine, OpCodes.ReadLine);

        Assert.Equal(VMValue.FromString(""), executor.GetValueInMemory(0));
        Assert.Equal(VMValue.Undefined, executor.GetValueInMemory(1));
    }

    [Fact]
    public void TestRead_WrongArgType_Errors()
    {
        ScriptChunk chunk = new ScriptChunk("main", [
            new ScriptInstruction(OpCodes.Read, [Args.Const(0)])
        ]);
        Script script = new Script("script", [chunk], [VMValue.FromInteger(0)]);

        Executor executor = TestExecutor.Create(script);
        Assert.False(executor.ExecuteScript());
    }

    [Fact]
    public void ReadLine_StoresTheLine()
        => Assert.Equal(VMValue.FromString("hello world"), Run("hello world", OpCodes.ReadLine).GetValueInMemory(0));

    [Fact]
    public void TestReadLine_WrongArgType_Errors()
    {
        ScriptChunk chunk = new ScriptChunk("main", [
            new ScriptInstruction(OpCodes.ReadLine, [Args.Const(0)])
        ]);
        Script script = new Script("script", [chunk], [VMValue.FromInteger(0)]);

        Executor executor = TestExecutor.Create(script);
        Assert.False(executor.ExecuteScript());
    }
}

