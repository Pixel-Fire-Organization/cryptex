using System.Globalization;
using System.Text;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.VM.Assembler;

/// <summary>
///     Prints a script as text assembly. <see cref="ScriptAssembler" /> makes a script from it that does the same. Only
///     constants that no instruction uses are lost. Missing names, as in a release script, are replaced by new ones.
/// </summary>
public static class ScriptDisassembler
{
    /// <param name="script">The script. It has to pass the validator.</param>
    /// <param name="limits">The limits for the validator. The default ones if <c>null</c>.</param>
    /// <exception cref="ArgumentException">The script is not valid.</exception>
    public static string Disassemble(Script script, ExecutorLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(script);
        if (!ScriptValidator.Validate(script, limits ?? ExecutorLimits.Default).IsValid)
            throw new ArgumentException("Only a script that passes the validator can be printed.", nameof(script));

        var text = new StringBuilder();
        foreach (var hook in script.Hooks)
            text.Append(".hook ").Append(hook).Append('\n');

        var chunkNames = NameChunks(script);
        if (chunkNames[script.EntryPoint] != "main")
            text.Append(".entry ").Append(AssemblyText.Name(chunkNames[script.EntryPoint])).Append('\n');

        for (var i = 0; i < script.Chunks.Length; i++)
        {
            if (text.Length > 0)
                text.Append('\n');
            Write(text, script, script.Chunks[i], chunkNames, chunkNames[i]);
        }

        return text.ToString();
    }

    private static void Write(StringBuilder text, Script script, ScriptChunk chunk, string[] chunkNames, string name)
    {
        text.Append(".chunk ").Append(AssemblyText.Name(name)).Append('\n');
        foreach (var (slot, variable) in chunk.DebugData?.Variables ?? [])
            text.Append(CultureInfo.InvariantCulture, $"    ; ${slot} is {AssemblyText.Name(variable)}\n");

        var labels = NameLabels(chunk);
        for (var i = 0; i < chunk.Instructions.Length; i++)
        {
            foreach (var label in labels.GetValueOrDefault(i) ?? [])
                text.Append(AssemblyText.Name(label)).Append(":\n");

            var instruction = chunk.Instructions[i];
            text.Append("    ").Append(instruction.Code.ToString().ToLowerInvariant());
            for (var j = 0; j < instruction.Args.Length; j++)
                text.Append(j == 0 ? " " : ", ").Append(Operand(script, instruction, instruction.Args[j], labels, chunkNames));
            text.Append('\n');
        }
    }

    private static string Operand(Script script, ScriptInstruction instruction, ScriptInstructionArgument operand,
        Dictionary<int, List<string>> labels, string[] chunkNames) => operand.Type switch
    {
        InstructionArgumentType.MemoryAddress => string.Create(CultureInfo.InvariantCulture, $"${operand.Value}"),
        InstructionArgumentType.Constant => Constant(script.ConstantsBlock.Get(operand.Value)),
        InstructionArgumentType.External => script.Hooks[operand.Value].Name,
        InstructionArgumentType.Label when instruction.Code is OpCodes.Call => AssemblyText.Name(chunkNames[operand.Value]),
        InstructionArgumentType.Label => AssemblyText.Name(labels[operand.Value][0]),
        _ => throw new InvalidOperationException($"The validator accepted an operand of type {operand.Type}.")
    };

    private static string Constant(VMValue value) => value.Kind switch
    {
        VMValueKind.String => AssemblyText.Quote(value.AsString()),
        // The point is what makes it a float.
        VMValueKind.Float => value.ToString() is var number && number.Contains('.') ? number : number + ".",
        VMValueKind.Undefined => AssemblyText.EMPTY,
        _ => value.ToString()
    };

    private static string[] NameChunks(Script script)
    {
        var used = script.Chunks.Select(chunk => chunk.ChunkName).OfType<string>().ToHashSet();
        return [.. script.Chunks.Select((chunk, i) => chunk.ChunkName ?? NewName(used, "chunk", i))];
    }

    // Nothing checks the debug data, so it may name a place twice, or one that does not exist.
    private static Dictionary<int, List<string>> NameLabels(ScriptChunk chunk)
    {
        var labels = new Dictionary<int, List<string>>();
        var used = new HashSet<string>();
        foreach (var (instruction, name) in chunk.DebugData?.Labels ?? [])
            if ((uint)instruction < (uint)chunk.Instructions.Length && used.Add(name))
                Add(instruction, name);

        foreach (var instruction in chunk.Instructions)
        {
            foreach (var operand in instruction.Args)
                if (operand.Type is InstructionArgumentType.Label && instruction.Code is not OpCodes.Call && !labels.ContainsKey(operand.Value))
                    Add(operand.Value, NewName(used, "label", operand.Value));
        }

        return labels;

        void Add(int instruction, string name)
        {
            if (!labels.TryGetValue(instruction, out var names))
                labels[instruction] = names = [];
            names.Add(name);
        }
    }

    private static string NewName(HashSet<string> used, string start, int number)
    {
        var name = string.Create(CultureInfo.InvariantCulture, $"{start}{number}");
        while (!used.Add(name))
            name += "_";
        return name;
    }
}
