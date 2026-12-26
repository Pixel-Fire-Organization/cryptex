using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Validation;
using Cryptex.VM.Hooks;

namespace Cryptex.Test;

/// <summary>
///     The opcode table tells the validator which operands are allowed, and each instruction checks them again.
///     A script is only usable if both agree.
/// </summary>
public sealed class OpCodeTableTest
{
    private const int MAX_OPERANDS = 3;

    private static readonly InstructionArgumentType[] OperandTypes = Enum.GetValues<InstructionArgumentType>();

    public static TheoryData<OpCodes> BuiltOpCodes()
    {
        var data = new TheoryData<OpCodes>();
        foreach (var code in Enum.GetValues<OpCodes>())
            // `term` is never allowed, whatever its operands are.
            if (!Errors(code, []).Any(e => e is ScriptValidationErrorCode.UnsupportedOpCode
                    or ScriptValidationErrorCode.InvalidOpCode or ScriptValidationErrorCode.TermNotAllowed))
                data.Add(code);

        return data;
    }

    [Theory]
    [MemberData(nameof(BuiltOpCodes))]
    public void ValidatorAndInstruction_AcceptTheSameOperands(OpCodes code)
    {
        var accepted = 0;
        foreach (var types in OperandLists())
        {
            var operands = types.Select(Operand).ToArray();
            var valid = !Errors(code, operands).Any(e => e is ScriptValidationErrorCode.ArgumentCountMismatch
                or ScriptValidationErrorCode.InvalidArgumentType);

            var executor = TestExecutor.Create(BuildScript(code, operands));
            executor.ExecuteScript();
            var ran = executor.LastError?.Code is not (ErrorCodes.VM2002_IncorrectAmountOfArgumentsSuppliedToInstruction
                or ErrorCodes.VM2003_InvalidArgumentTypeSpecifiedForInstruction);

            Assert.True(valid == ran,
                $"{code}({string.Join(", ", types)}): validator accepts: {valid}, instruction accepts: {ran}");
            accepted += valid ? 1 : 0;
        }

        Assert.True(accepted > 0, $"No operands are accepted for {code}.");
    }

    internal static IEnumerable<ScriptInstructionArgument[]> ValidOperandLists(OpCodes code)
        => OperandLists().Select(types => types.Select(Operand).ToArray()).Where(operands => !Errors(code, operands).Any());

    private static IEnumerable<ScriptValidationErrorCode> Errors(OpCodes code, ScriptInstructionArgument[] operands)
        => ScriptValidator.Validate(BuildScript(code, operands)).Errors.Select(e => e.Code);

    // Label 1 lets jumps leave the instruction.
    // The second chunk lets it lead somewhere in a call, too.
    internal static Script BuildScript(OpCodes code, ScriptInstructionArgument[] operands) => new("table",
        [
            Args.Chunk("main", [new ScriptInstruction(code, operands), new ScriptInstruction(OpCodes.Exit, [Args.Const(0)])]),
            Args.Chunk("other", [])
        ],
        [ConstantFor(code)]) { Hooks = [new HookSignature("Test::Hook", [])] };

    /// <summary>A constant that the opcode can use: 0 keeps `nop` short and is a known code for `crash`.</summary>
    internal static VMValue ConstantFor(OpCodes code)
        => VMValue.FromInteger(code is OpCodes.DivImm or OpCodes.ModImm ? 1 : 0);

    private static ScriptInstructionArgument Operand(InstructionArgumentType type)
        => new(type == InstructionArgumentType.Label ? 1 : 0, type);

    private static IEnumerable<InstructionArgumentType[]> OperandLists()
    {
        IEnumerable<InstructionArgumentType[]> lists = [[]];
        for (var count = 0; count <= MAX_OPERANDS; count++)
        {
            foreach (var list in lists)
                yield return list;

            lists = lists.SelectMany(list => OperandTypes.Select(type => list.Append(type).ToArray())).ToArray();
        }
    }
}
