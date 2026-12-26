using Cryptex.VM.Assembler;
using Cryptex.VM.Composition;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.Compiler;

/// <summary>
///     Functions that generated code calls. A script only gets those that it uses. Their names contain a space, so no
///     function of the source has the same.
/// </summary>
/// <remarks>
///     A list is an array of two arrays: element 0 is an array with the elements and room for more, element 1 is an
///     array with only the length. Variables share the outer array, so all of them see a list that has grown.
/// </remarks>
internal sealed class RuntimeLibrary
{
    /// <summary>Takes a list and a value, and returns the new length.</summary>
    internal const string APPEND = "list append";

    /// <summary>Takes a list, and returns an array with exactly its elements.</summary>
    internal const string TO_ARRAY = "list to array";

    private const string SOURCE = """
        .entry "list append"

        .chunk "list append"
            arraccess $2, $0, 0     ; the elements
            arraccess $3, $0, 1
            arraccess $4, $3, 0     ; the length
            arrlen $5, $2
            cmp $4, $5
            jls store
            addimm $5, 16           ; no room, so move to a larger array
            arrcreate $6, $5
            load $7, 0
        next:
            cmp $7, $4
            jge moved
            arraccess $8, $2, $7
            arrset $8, $6, $7
            inc $7
            jmp next
        moved:
            arrset $6, $0, 0
            load $2, $6
        store:
            arrset $1, $2, $4
            inc $4
            arrset $4, $3, 0
            res $4
            ret

        .chunk "list to array"
            arraccess $1, $0, 0
            arraccess $2, $0, 1
            arraccess $2, $2, 0
            arrcreate $3, $2
            load $4, 0
        next:
            cmp $4, $2
            jge end
            arraccess $5, $1, $4
            arrset $5, $3, $4
            inc $4
            jmp next
        end:
            res $3
            ret
        """;

    private readonly SortedSet<string> m_used = new(StringComparer.Ordinal);

    internal string Use(string name)
    {
        m_used.Add(name);
        return name;
    }

    internal void AddTo(ScriptComposer composer, ConstantTable constants)
    {
        if (m_used.Count == 0)
            return;

        if (!ScriptAssembler.TryAssemble(SOURCE, out var library, out var errors))
            throw new InvalidOperationException(string.Join("; ", errors));

        var values = ScriptComposer.FromExisting(library);
        foreach (var chunk in library.Chunks)
            if (m_used.Contains(chunk.ChunkName!))
                composer.AddChunk(new ScriptChunk(chunk.ChunkName, [.. chunk.Instructions.Select(Move)]));

        ScriptInstruction Move(ScriptInstruction instruction) => new(instruction.Code,
            [.. instruction.Args.Select(operand => operand.Type is InstructionArgumentType.Constant ? constants.Get(values.GetConstant(operand.Value)) : operand)]);
    }
}
