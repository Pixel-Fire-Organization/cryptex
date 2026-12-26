using Cryptex.VM.Execution.OperationCodes;

namespace Cryptex.Test;

public sealed class ErrorCodesTest
{
    public static TheoryData<ErrorCodes> AllCodes() => new(Enum.GetValues<ErrorCodes>());

    [Theory]
    [MemberData(nameof(AllCodes))]
    public void EveryCode_HasAMessageAndTheNumberInItsName(ErrorCodes code)
    {
        Assert.NotEmpty(code.ToMessage());
        Assert.Matches($"^(SYS|VM)0*{(int)code}_", code.ToString());
    }

    // Everything else is fatal. A limit in this list could be ignored by a script.
    [Fact]
    public void RecoverableCodes_AreExactlyThese() => Assert.Equal(
        [
            ErrorCodes.VM2014_InvalidInputProvided,
            ErrorCodes.VM2031_StringPositionOutOfRange,
            ErrorCodes.VM2032_TextIsNotANumber,
            ErrorCodes.VM2037_NoInputAvailable, ErrorCodes.VM2040_IntegerOutsideFloatRange
        ],
        Enum.GetValues<ErrorCodes>().Where(code => code.IsRecoverable()));

    [Theory]
    [MemberData(nameof(AllCodes))]
    public void Crash_IsAlwaysFatal(ErrorCodes code)
    {
        var executor = TestExecutor.Create(Args.Build("crash", [VMValue.FromInteger((int)code)],
            new ScriptInstruction(OpCodes.Crash, [Args.Const(0)])));

        Assert.False(executor.ExecuteScript());
        Assert.Equal(code, executor.LastError!.Code);
        Assert.Null(executor.PendingError);
    }
}
