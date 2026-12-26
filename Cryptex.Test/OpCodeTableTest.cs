using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Test;

/// <summary>
///     The opcode table tells the validator which operands are allowed, and each instruction checks them again.
///     A script is only usable if both agree.
/// </summary>
[Collection(ErrorOutput.NAME)]
public sealed class OpCodeTableTest
{
    private const int MAX_OPERANDS = 3;

    private static readonly InstructionArgumentType[] OperandTypes = Enum.GetValues<InstructionArgumentType>();

    public static TheoryData<OpCodes> BuiltOpCodes()
    {
        var data = new TheoryData<OpCodes>();
        foreach (var code in Enum.GetValues<OpCodes>())
            // `term` stops the VM whatever its operands are.
            if (code != OpCodes.Term && !Errors(code, []).Any(e => e is ScriptValidationErrorCode.UnsupportedOpCode))
                data.Add(code);

        return data;
    }

    [Theory]
    [MemberData(nameof(BuiltOpCodes))]
    public void ValidatorAndInstruction_AcceptTheSameOperands(OpCodes code)
    {
        var input = Console.In;
        Console.SetIn(TextReader.Null);
        try
        {
            var accepted = 0;
            foreach (var types in OperandLists())
            {
                var operands = types.Select(Operand).ToArray();
                var valid = !Errors(code, operands).Any(e => e is ScriptValidationErrorCode.ArgumentCountMismatch
                    or ScriptValidationErrorCode.InvalidArgumentType);

                var executor = new Executor(BuildScript(code, operands));
                var output = ErrorOutput.Capture(() => executor.ExecuteScript());
                var ran = !output.Contains(" 2002 ") && !output.Contains(" 2003 ");

                Assert.True(valid == ran,
                    $"{code}({string.Join(", ", types)}): validator accepts: {valid}, instruction accepts: {ran}");
                accepted += valid ? 1 : 0;
            }

            Assert.True(accepted > 0, $"No operands are accepted for {code}.");
        }
        finally
        {
            Console.SetIn(input);
        }
    }

    internal static IEnumerable<ScriptInstructionArgument[]> ValidOperandLists(OpCodes code)
        => OperandLists().Select(types => types.Select(Operand).ToArray()).Where(operands => !Errors(code, operands).Any());

    private static IEnumerable<ScriptValidationErrorCode> Errors(OpCodes code, ScriptInstructionArgument[] operands)
        => ScriptValidator.Validate(BuildScript(code, operands)).Errors.Select(e => e.Code);

    // The constant 0 keeps `nop` short, and label 1 lets jumps leave the instruction.
    private static Script BuildScript(OpCodes code, ScriptInstructionArgument[] operands) => Args.Build("table",
        [VMValue.FromInteger(0)],
        new ScriptInstruction(code, operands),
        new ScriptInstruction(OpCodes.Exit, [Args.Const(0)]));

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
