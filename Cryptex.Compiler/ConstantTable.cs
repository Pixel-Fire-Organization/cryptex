using Cryptex.VM.Composition;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.Compiler;

/// <summary>Adds each constant to the script only once.</summary>
internal sealed class ConstantTable(ScriptComposer script)
{
    // By text, because 1.5 and 1.50 are equal but print differently.
    private readonly Dictionary<(VMValueKind, string), int> m_indexes = [];

    internal ScriptInstructionArgument Get(VMValue value)
    {
        var key = (value.Kind, value.ToString());
        if (!m_indexes.TryGetValue(key, out var index))
            m_indexes[key] = index = script.AddConstant(value);

        return new ScriptInstructionArgument(index, InstructionArgumentType.Constant);
    }
}
